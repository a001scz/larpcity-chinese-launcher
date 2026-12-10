using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

internal sealed partial class ChineseLauncher
{
    private static string PsLiteral(string value)
    {
        return "'" + (value ?? "").Replace("'", "''") + "'";
    }

    private string CreateUpdaterScript(string stage, string launcherUpdate, string tag, int launcherPid)
    {
        StringBuilder s = new StringBuilder();
        s.AppendLine("$ErrorActionPreference = 'Stop'");
        s.AppendLine("$root = " + PsLiteral(root));
        s.AppendLine("$stage = " + PsLiteral(stage));
        s.AppendLine("$launcherUpdate = " + PsLiteral(launcherUpdate));
        s.AppendLine("$tag = " + PsLiteral(tag));
        s.AppendLine("$launcherPid = " + launcherPid);
        s.AppendLine("$work = Split-Path -Parent $launcherUpdate");
        s.AppendLine("$log = Join-Path $work 'install-update.log'");
        s.AppendLine("$backup = $null");
        s.AppendLine("$dataBackup = $null");
        s.AppendLine("function Write-Log([string]$text) { Add-Content -LiteralPath $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $text) -Encoding UTF8 }");
        s.AppendLine("try {");
        s.AppendLine("  Write-Log ('Preparing ' + $tag)");
        s.AppendLine("  while (Get-Process -Id $launcherPid -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 400 }");
        s.AppendLine("  if (Get-Process -Name 'larp' -ErrorAction SilentlyContinue) { throw 'LarpCity is still running. Close the game and run the update again.' }");
        s.AppendLine("  if (!(Test-Path -LiteralPath (Join-Path $stage 'bin\\larp.exe'))) { throw 'The staged FULL package is incomplete.' }");
        s.AppendLine("  $stamp = Get-Date -Format 'yyyyMMdd-HHmmss'");
        s.AppendLine("  $backup = Join-Path $root ('update-backups\\auto-pre-' + $tag + '-' + $stamp)");
        s.AppendLine("  New-Item -ItemType Directory -Path $backup -Force | Out-Null");
        s.AppendLine("  $stageFiles = Get-ChildItem -LiteralPath $stage -Recurse -File");
        s.AppendLine("  foreach ($file in $stageFiles) {");
        s.AppendLine("    $rel = $file.FullName.Substring($stage.Length).TrimStart([char]92)");
        s.AppendLine("    $target = Join-Path $root $rel");
        s.AppendLine("    if (Test-Path -LiteralPath $target) { $dest = Join-Path $backup $rel; New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force | Out-Null; Copy-Item -LiteralPath $target -Destination $dest -Force }");
        s.AppendLine("  }");
        s.AppendLine("  $preserve = @('options.ini','controls.ini','launcher-settings.ini','game-dir.txt','user.ps1','user.env')");
        s.AppendLine("  foreach ($rel in ($preserve + @('LarpCity 中文启动器.exe'))) {");
        s.AppendLine("    $source = Join-Path $root $rel; if (Test-Path -LiteralPath $source) { $dest = Join-Path $backup $rel; New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force | Out-Null; Copy-Item -LiteralPath $source -Destination $dest -Force }");
        s.AppendLine("  }");
        s.AppendLine("  $data = Join-Path $root 'data'");
        s.AppendLine("  if (Test-Path -LiteralPath $data) { $dataBackup = Join-Path $root ('data-backups\\auto-pre-' + $tag + '-' + $stamp); New-Item -ItemType Directory -Path $dataBackup -Force | Out-Null; Get-ChildItem -LiteralPath $data -Force | Copy-Item -Destination $dataBackup -Recurse -Force }");
        s.AppendLine("  Write-Log 'Backup completed'");
        s.AppendLine("  Get-ChildItem -LiteralPath $stage -Force | Copy-Item -Destination $root -Recurse -Force");
        s.AppendLine("  foreach ($rel in $preserve) {");
        s.AppendLine("    $saved = Join-Path $backup $rel");
        s.AppendLine("    if (Test-Path -LiteralPath $saved) { Copy-Item -LiteralPath $saved -Destination (Join-Path $root $rel) -Force }");
        s.AppendLine("  }");
        s.AppendLine("  Copy-Item -LiteralPath $launcherUpdate -Destination (Join-Path $root 'LarpCity 中文启动器.exe') -Force");
        s.AppendLine("  $issues = @(); $checked = 0");
        s.AppendLine("  foreach ($file in $stageFiles) {");
        s.AppendLine("    $rel = $file.FullName.Substring($stage.Length).TrimStart([char]92)");
        s.AppendLine("    if ($preserve -contains $rel) { continue }");
        s.AppendLine("    $target = Join-Path $root $rel; $checked++");
        s.AppendLine("    if (!(Test-Path -LiteralPath $target)) { $issues += ('MISSING ' + $rel); continue }");
        s.AppendLine("    if ((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash) { $issues += ('DIFF ' + $rel) }");
        s.AppendLine("  }");
        s.AppendLine("  if ($issues.Count -gt 0) { throw ('Installed file verification failed: ' + ($issues -join ', ')) }");
        s.AppendLine("  $launcherHash = (Get-FileHash -LiteralPath $launcherUpdate -Algorithm SHA256).Hash");
        s.AppendLine("  if ($launcherHash -ne (Get-FileHash -LiteralPath (Join-Path $root 'LarpCity 中文启动器.exe') -Algorithm SHA256).Hash) { throw 'Launcher verification failed.' }");
        s.AppendLine("  $result = 'Updated to ' + $tag + '; files checked: ' + $checked + '; backup: ' + $backup");
        s.AppendLine("  Write-Log $result");
        s.AppendLine("  Set-Content -LiteralPath (Join-Path $work 'update-success.txt') -Value $result -Encoding UTF8");
        s.AppendLine("  Start-Process -FilePath (Join-Path $root 'LarpCity 中文启动器.exe') -WorkingDirectory $root");
        s.AppendLine("} catch {");
        s.AppendLine("  $failure = $_.Exception.Message");
        s.AppendLine("  Write-Log ('FAILED: ' + $failure)");
        s.AppendLine("  if ($backup -and (Test-Path -LiteralPath $backup)) {");
        s.AppendLine("    try { Get-ChildItem -LiteralPath $backup -Recurse -File | ForEach-Object { $rel = $_.FullName.Substring($backup.Length).TrimStart([char]92); Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $root $rel) -Force }; Write-Log 'Previous files restored' } catch { Write-Log ('Restore failed: ' + $_.Exception.Message) }");
        s.AppendLine("  }");
        s.AppendLine("  if ($dataBackup -and (Test-Path -LiteralPath $dataBackup)) {");
        s.AppendLine("    try { Get-ChildItem -LiteralPath $dataBackup -Recurse -File | ForEach-Object { $rel = $_.FullName.Substring($dataBackup.Length).TrimStart([char]92); $dest = Join-Path (Join-Path $root 'data') $rel; New-Item -ItemType Directory -Path (Split-Path -Parent $dest) -Force | Out-Null; Copy-Item -LiteralPath $_.FullName -Destination $dest -Force }; Write-Log 'Previous data restored' } catch { Write-Log ('Data restore failed: ' + $_.Exception.Message) }");
        s.AppendLine("  }");
        s.AppendLine("  Set-Content -LiteralPath (Join-Path $work 'update-failed.txt') -Value $failure -Encoding UTF8");
        s.AppendLine("  Add-Type -AssemblyName System.Windows.Forms");
        s.AppendLine("  [System.Windows.Forms.MessageBox]::Show('自动更新失败，已尝试恢复更新前文件。' + [Environment]::NewLine + [Environment]::NewLine + $failure + [Environment]::NewLine + [Environment]::NewLine + '日志：' + $log, 'LarpCity 更新失败', [System.Windows.Forms.MessageBoxButtons]::OK, [System.Windows.Forms.MessageBoxIcon]::Error) | Out-Null");
        s.AppendLine("}");
        return s.ToString();
    }

    public int UpdateModuleSelfTest()
    {
        StringBuilder report = new StringBuilder();
        report.AppendLine("LarpCity 更新模块自检 " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        bool ok = false;
        try
        {
            List<LarpRelease> releases = FetchReleases();
            LarpRelease compatible = null;
            foreach (LarpRelease release in releases) { if (release.FullAsset() != null) { compatible = release; break; } }
            if (compatible == null) throw new InvalidDataException("没有 Windows NVIDIA FULL 发布");
            string directory = Path.Combine(root, @"updates\self-test");
            Directory.CreateDirectory(directory);
            Dictionary<string, string> hashes = ExpectedHashes(compatible, directory);
            if (!hashes.ContainsKey("zip")) throw new InvalidDataException("无法读取 FULL 包校验值");
            string codeOnly = TranslateMarkdown("```powershell\nlarp.exe config\n```");
            bool codeKept = codeOnly.Contains("larp.exe config");
            List<string> markerParts = new List<string>();
            for (int i = 0; i < 11; i++) markerParts.Add("part" + i);
            string markerTest = RestoreTranslationParts("__LARP0__ _LARP1__ __LARP2__ __LARP3__ __LARP4__ __LARP5__ __LARP6__ __LARP7__ __LARP8__ __LARP9__ __LARP10__", markerParts);
            bool markersKept = markerTest == "part0 part1 part2 part3 part4 part5 part6 part7 part8 part9 part10";
            string splitItems = NormalizeOrderedItemsForTest("1。首先 2。其次 3。最后");
            string splitItemsNoSpace = NormalizeOrderedItemsForTest("1。首先。2。其次。3。最后");
            bool orderedSplit = splitItems == "1。首先\n2。其次\n3。最后" &&
                splitItemsNoSpace == "1。首先。\n2。其次。\n3。最后";
            RichTextBox notesTest = new RichTextBox();
            notesTest.Font = new System.Drawing.Font("Microsoft YaHei UI", 9.5F);
            RenderReleaseNotes(notesTest, "### Fixed\n\n- **Startup crash** fixed for 711 of 1,110 programs at `+0x2473e88`.\n\n1。首先。2。其次。3。最后\n\n```powershell\nlarp.exe config\n```");
            string formatted = notesTest.Text;
            bool formattingKept = formatted.Contains("•") && formatted.Contains("1.  首先") &&
                formatted.Contains("2.  其次") && formatted.Contains("3.  最后") &&
                formatted.Contains("711") && formatted.Contains("1,110") && formatted.Contains("+0x2473e88") &&
                formatted.Contains("larp.exe config") && !formatted.Contains("###") &&
                !formatted.Contains("**") && !formatted.Contains("```");
            notesTest.Dispose();
            string script = CreateUpdaterScript(Path.Combine(directory, "extracted\\Larp"), Path.Combine(directory, "launcher.update"), compatible.tag_name, 999999);
            File.WriteAllText(Path.Combine(directory, "install-update-test.ps1"), script, new UTF8Encoding(true));
            report.AppendLine("发布查询：通过，共 " + releases.Count + " 个版本");
            report.AppendLine("最新兼容全量版：" + compatible.tag_name);
            report.AppendLine("FULL SHA-256：" + hashes["zip"]);
            report.AppendLine("主程序校验值：" + (hashes.ContainsKey("exe") ? hashes["exe"] : "发布未单列（FULL 校验已足够）"));
            report.AppendLine("代码保留：" + (codeKept ? "通过" : "失败"));
            report.AppendLine("多位标记恢复：" + (markersKept ? "通过" : "失败"));
            report.AppendLine("连续编号拆分：" + (orderedSplit ? "通过" : "失败"));
            report.AppendLine("日志排版与技术内容保留：" + (formattingKept ? "通过" : "失败"));
            report.AppendLine("安装脚本生成：通过（未执行）");
            try
            {
                string translated = TranslateMarkdown("### Fixed\n- Fixed a startup crash for 711 of 1,110 programs at `+0x2473e88`.");
                bool chinese = Regex.IsMatch(translated, "[\u4e00-\u9fff]");
                bool technicalKept = translated.Contains("711") && translated.Contains("1,110") && translated.Contains("`+0x2473e88`");
                report.AppendLine("中文翻译：" + (chinese ? "通过" : "未返回中文"));
                report.AppendLine("数字与行内代码保留：" + (technicalKept ? "通过" : "失败"));
                report.AppendLine("翻译样例：\r\n" + translated);
            }
            catch (Exception translationError)
            {
                report.AppendLine("中文翻译：公共服务暂不可用（不影响更新）：" + translationError.Message);
            }
            ok = codeKept && markersKept && orderedSplit && formattingKept;
        }
        catch (Exception ex)
        {
            report.AppendLine("失败：" + ex);
        }
        Directory.CreateDirectory(Path.Combine(root, "logs"));
        File.WriteAllText(Path.Combine(root, @"logs\update-self-test.log"), report.ToString(), new UTF8Encoding(false));
        return ok ? 0 : 1;
    }
}
