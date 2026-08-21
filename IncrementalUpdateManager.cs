// 司南工具箱 (WINHELP)
// Copyright (c) 2025-2026 YYRMM
// 本软件以 MIT 许可证发布，详见 LICENSE。
// 你可以自由使用、复制、修改和分发本软件（含商业用途），
// 但须保留版权与许可声明；本软件按“现状”提供，不含任何担保。

using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;

namespace WINHELP
{
    /// <summary>
    /// 增量更新管理器（v5.9.0）—— 清单差量 + 整包兜底。
    /// <para>
    /// 发布形态（由 tools/New-Release.ps1 生成）：
    /// - manifest-v{版本}.json：发布目录全部文件的 SHA-256 清单；
    /// - patch-v{旧}_to-v{新}.zip：相对上一版仅含变更文件的差量包；
    /// - 完整安装包 .exe（兜底，沿用 UpdateManager 原有流程）。
    /// </para>
    /// <para>
    /// 更新流程：
    /// ① 拉取最新 Release 资产清单；② 存在匹配当前版本的差量包时走增量：
    /// 下载补丁 → 逐文件 SHA-256 校验（以官方清单为准）→ 暂存到临时目录；
    /// ③ 应用前备份被替换文件到回滚目录；④ 生成 apply_update.cmd：
    /// 等待主进程退出 → robocopy 覆盖（失败自动回滚）→ 重启应用；
    /// ⑤ 安装目录无写权限（如 Program Files）或任一校验失败 → 回退完整安装包。
    /// </para>
    /// </summary>
    public static class IncrementalUpdateManager
    {
        private const string GITHUB_OWNER = "YYRMMAYO";
        private const string GITHUB_REPO = "WINhelper";

        /// <summary>最新版本的资产集合（清单 / 差量包 / 安装包）。</summary>
        public sealed class RemoteAssets
        {
            public string Version { get; init; } = "";
            public string? ManifestUrl { get; init; }
            /// <summary>匹配「当前运行版本 → 最新版本」的差量包；无直连补丁时为 null。</summary>
            public string? PatchUrl { get; init; }
            public string? InstallerUrl { get; init; }
        }

        public sealed class UpdateManifest
        {
            public string Version { get; set; } = "";
            public string GeneratedAt { get; set; } = "";
            public List<FileEntry> Files { get; set; } = new();
        }

        public sealed class FileEntry
        {
            public string Path { get; set; } = "";
            public string Sha256 { get; set; } = "";
            public long Size { get; set; }
        }

        /// <summary>本地与远端清单的差异结果。</summary>
        public sealed class DiffResult
        {
            public List<FileEntry> Changed { get; } = new();
            public int UnchangedCount { get; set; }
        }

        // ===== 资产发现 =====

        /// <summary>
        /// 查询最新 Release 的清单 / 差量包 / 安装包地址。
        /// 差量包命名约定：patch-v{本地版本}_to-v{目标版本}.zip。
        /// </summary>
        public static async Task<RemoteAssets?> GetRemoteAssetsAsync(string localVersion, CancellationToken ct = default)
        {
            try
            {
                using var cts = HttpClientProvider.Timeout(10);
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, ct);

                // 1) 遍历 tags 取最高版本（与 UpdateManager 相同的解析逻辑）
                var tagsJson = await HttpClientProvider.Shared.GetStringAsync(
                    $"https://api.github.com/repos/{GITHUB_OWNER}/{GITHUB_REPO}/tags", linked.Token);
                string remoteVer;
                using (var doc = JsonDocument.Parse(tagsJson))
                {
                    var root = doc.RootElement;
                    if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return null;
                    Version? max = null; string ver = "";
                    foreach (var tag in root.EnumerateArray())
                    {
                        var name = tag.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "";
                        if (string.IsNullOrEmpty(name)) continue;
                        var candidate = name.StartsWith("v", StringComparison.OrdinalIgnoreCase) ? name[1..] : name;
                        if (!Version.TryParse(candidate, out var v)) continue;
                        if (max == null || v > max) { max = v; ver = candidate; }
                    }
                    if (max == null) return null;
                    remoteVer = ver;
                }

                // 2) 查询该 tag 的 Release 资产
                var relJson = await HttpClientProvider.Shared.GetStringAsync(
                    $"https://api.github.com/repos/{GITHUB_OWNER}/{GITHUB_REPO}/releases/tags/v{remoteVer}", linked.Token);
                using var relDoc = JsonDocument.Parse(relJson);
                var relRoot = relDoc.RootElement;

                string? manifestUrl = null, patchUrl = null, installerUrl = null;
                string wantPatch = $"patch-v{localVersion}_to-v{remoteVer}.zip";
                if (relRoot.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in assets.EnumerateArray())
                    {
                        if (!a.TryGetProperty("name", out var nameEl)) continue;
                        string name = nameEl.GetString() ?? "";
                        string url = a.TryGetProperty("browser_download_url", out var urlEl)
                            ? urlEl.GetString() ?? "" : "";
                        if (string.IsNullOrEmpty(url)) continue;

                        if (string.Equals(name, $"manifest-v{remoteVer}.json", StringComparison.OrdinalIgnoreCase))
                            manifestUrl = url;
                        else if (string.Equals(name, wantPatch, StringComparison.OrdinalIgnoreCase))
                            patchUrl = url;
                        else if (installerUrl == null && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                            installerUrl = url;
                    }
                }

                return new RemoteAssets
                {
                    Version = remoteVer,
                    ManifestUrl = manifestUrl,
                    PatchUrl = patchUrl,
                    InstallerUrl = installerUrl,
                };
            }
            catch (HttpRequestException) { return null; }
            catch (TaskCanceledException) { return null; }
            catch (JsonException) { return null; }
        }

        // ===== 清单 =====

        /// <summary>下载并解析官方文件清单。</summary>
        public static async Task<UpdateManifest?> DownloadManifestAsync(string url, CancellationToken ct = default)
        {
            try
            {
                if (!IsTrustedGithubUrl(url)) return null;
                using var cts = HttpClientProvider.Timeout(30);
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, ct);
                var json = await HttpClientProvider.Shared.GetStringAsync(url, linked.Token);
                var manifest = JsonSerializer.Deserialize<UpdateManifest>(json);
                if (manifest == null || manifest.Files.Count == 0) return null;
                foreach (var f in manifest.Files)
                {
                    if (!IsSafeRelativePath(f.Path) || !IsValidSha256(f.Sha256)) return null;
                }
                return manifest;
            }
            catch { return null; }
        }

        /// <summary>计算本地应用目录与清单的差异（哈希不一致或缺失即视为需更新）。</summary>
        public static DiffResult ComputeDiff(UpdateManifest manifest, string appDir)
        {
            var result = new DiffResult();
            string baseFull = Path.GetFullPath(appDir);
            foreach (var f in manifest.Files)
            {
                string local = Path.Combine(baseFull, f.Path.Replace('/', '\\'));
                bool changed = true;
                try
                {
                    if (File.Exists(local) && new FileInfo(local).Length == f.Size)
                        changed = HashFile(local) != f.Sha256.ToLowerInvariant();
                }
                catch { changed = true; }
                if (changed) result.Changed.Add(f);
                else result.UnchangedCount++;
            }
            return result;
        }

        // ===== 差量包下载与暂存 =====

        /// <summary>
        /// 下载差量包并暂存解压。压缩包内每个文件都必须出现在官方清单中且 SHA-256 一致，
        /// 任何一项不符即整体失败（返回 null 并清理），绝不部分应用。
        /// </summary>
        public static async Task<string?> DownloadAndStagePatchAsync(
            string patchUrl, UpdateManifest manifest, string appDir,
            IProgress<(long Read, long Total)>? progress = null, CancellationToken ct = default)
        {
            if (!IsTrustedGithubUrl(patchUrl)) return null;

            string tmpZip = Path.Combine(Path.GetTempPath(), $"winhelp_patch_{Guid.NewGuid():N}.zip");
            string stageDir = Path.Combine(Path.GetTempPath(), $"winhelp_stage_{Guid.NewGuid():N}");
            try
            {
                using (var cts = HttpClientProvider.Timeout(600))
                using (var linked = CancellationTokenSource.CreateLinkedTokenSource(cts.Token, ct))
                {
                    using var resp = await HttpClientProvider.Shared.GetAsync(
                        patchUrl, HttpCompletionOption.ResponseHeadersRead, linked.Token);
                    resp.EnsureSuccessStatusCode();
                    var finalHost = resp.RequestMessage?.RequestUri?.Host;
                    if (string.IsNullOrEmpty(finalHost) || !SafeUrl.IsTrustedHost(finalHost)) return null;

                    long total = resp.Content.Headers.ContentLength ?? 0;
                    await using var src = await resp.Content.ReadAsStreamAsync(linked.Token);
                    await using var dst = File.Create(tmpZip);
                    var buf = new byte[81920];
                    long read = 0; int n;
                    while ((n = await src.ReadAsync(buf, linked.Token)) > 0)
                    {
                        await dst.WriteAsync(buf.AsMemory(0, n), linked.Token);
                        read += n;
                        progress?.Report((read, total));
                    }
                }

                // 解压到暂存目录并逐文件校验
                ZipFile.ExtractToDirectory(tmpZip, stageDir, overwriteFiles: true);
                string baseFull = Path.GetFullPath(appDir);

                // 补丁内不允许出现清单之外的文件（防夹带）
                foreach (var path in Directory.EnumerateFiles(stageDir, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(stageDir, path).Replace('\\', '/');
                    var entry = manifest.Files.FirstOrDefault(f =>
                        string.Equals(f.Path, rel, StringComparison.OrdinalIgnoreCase));
                    if (entry == null) return null;
                    if (HashFile(path) != entry.Sha256.ToLowerInvariant()) return null;
                }
                return stageDir;
            }
            catch
            {
                TryDeleteDir(stageDir);
                TryDeleteFile(tmpZip);
                return null;
            }
            finally
            {
                TryDeleteFile(tmpZip);
            }
        }

        // ===== 应用更新 =====

        /// <summary>
        /// 应用暂存的更新：备份将被替换的文件 → 写 apply_update.cmd → 启动脚本。
        /// 脚本等待主进程退出后 robocopy 覆盖（失败自动从备份回滚）并重启应用。
        /// 返回 false 表示无法应用（无写权限等），调用方应回退完整安装包。
        /// </summary>
        public static bool TryApply(string stageDir, out string error)
        {
            error = "";
            string appDir = AppContext.BaseDirectory!;
            string exePath = Environment.ProcessPath ?? "";
            if (string.IsNullOrEmpty(exePath) || !Directory.Exists(stageDir)) { error = "invalid"; return false; }

            // ① 写权限探测：不能写入则交给整包安装器（其自带提权）
            try
            {
                string probe = Path.Combine(appDir, $".upd_probe_{Guid.NewGuid():N}.tmp");
                File.WriteAllText(probe, "1");
                File.Delete(probe);
            }
            catch (UnauthorizedAccessException) { error = "no-write-permission"; return false; }
            catch (IOException) { error = "io-error"; return false; }

            string backupDir = Path.Combine(Path.GetTempPath(), $"winhelp_backup_{DateTime.Now:yyyyMMdd_HHmmss}");
            string applyCmd = Path.Combine(stageDir, "apply_update.cmd");

            try
            {
                // ② 备份将被覆盖的现有文件（供失败回滚）
                foreach (var src in Directory.EnumerateFiles(stageDir, "*", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(stageDir, src);
                    string cur = Path.Combine(appDir, rel);
                    if (!File.Exists(cur)) continue;
                    string bak = Path.Combine(backupDir, rel);
                    Directory.CreateDirectory(Path.GetDirectoryName(bak)!);
                    File.Copy(cur, bak, overwrite: true);
                }

                // ③ 生成应用脚本（等待退出 → 覆盖 → 失败回滚 → 重启 → 自清理）
                int pid = Environment.ProcessId;
                string exeName = Path.GetFileName(exePath);
                string script =
                    "@echo off\r\n" +
                    "setlocal enabledelayedexpansion\r\n" +
                    $"set \"APPDIR={appDir}\"\r\n" +
                    $"set \"STAGE={stageDir}\"\r\n" +
                    $"set \"BACKUP={backupDir}\"\r\n" +
                    $"set \"EXE={exeName}\"\r\n" +
                    "set /a n=0\r\n" +
                    ":wait\r\n" +
                    $"tasklist /fi \"pid eq {pid}\" 2>nul | find \"{pid}\" >nul\r\n" +
                    "if not errorlevel 1 (\r\n" +
                    "  timeout /t 1 /nobreak >nul\r\n" +
                    "  set /a n+=1\r\n" +
                    "  if !n! lss 20 goto wait\r\n" +
                    ")\r\n" +
                    "robocopy \"%STAGE%\" \"%APPDIR%\" /E /NJH /NJS /NFL /NDL /NP >nul\r\n" +
                    "if errorlevel 8 (\r\n" +
                    "  robocopy \"%BACKUP%\" \"%APPDIR%\" /E /MOV /NJH /NJS /NFL /NDL /NP >nul\r\n" +
                    "  exit /b 1\r\n" +
                    ")\r\n" +
                    "start \"\" \"%APPDIR%\\%EXE%\"\r\n" +
                    "rd /s /q \"%STAGE%\"\r\n" +
                    "exit /b 0\r\n";
                File.WriteAllText(applyCmd, script);

                // ④ 启动脚本（隐藏窗口），随后由调用方关闭主程序
                Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{applyCmd}\"")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WindowStyle = ProcessWindowStyle.Hidden,
                });
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        // ===== 工具 =====

        private static string HashFile(string path)
        {
            using var fs = File.OpenRead(path);
            using var sha = SHA256.Create();
            return Convert.ToHexString(sha.ComputeHash(fs)).ToLowerInvariant();
        }

        private static bool IsValidSha256(string s)
            => !string.IsNullOrWhiteSpace(s) && s.Length == 64
               && s.All(c => char.IsAsciiHexDigit(c));

        /// <summary>相对路径安全校验：拒绝绝对路径、盘符、.. 上跳与非法字符（防路径穿越）。</summary>
        private static bool IsSafeRelativePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            if (Path.IsPathRooted(path) || path.Contains(':') || path.Contains("..", StringComparison.Ordinal))
                return false;
            string full = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory!, path));
            return full.StartsWith(Path.GetFullPath(AppContext.BaseDirectory!), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>仅允许 GitHub 可信域名（与 SafeUrl 白名单一致）。</summary>
        private static bool IsTrustedGithubUrl(string url)
            => Uri.TryCreate(url, UriKind.Absolute, out var u)
               && (u.Scheme == Uri.UriSchemeHttps)
               && SafeUrl.IsTrustedHost(u.Host);

        private static void TryDeleteFile(string path) { try { if (File.Exists(path)) File.Delete(path); } catch { } }
        private static void TryDeleteDir(string path) { try { if (Directory.Exists(path)) Directory.Delete(path, true); } catch { } }
    }
}
