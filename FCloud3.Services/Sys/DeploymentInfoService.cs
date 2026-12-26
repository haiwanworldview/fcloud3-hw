using System.Diagnostics;
using System.Text.Json;

namespace FCloud3.Services.Sys
{
    /// <summary>
    /// 部署版本信息：服务器启动时间，以及可选的构建分支/提交号/提交时间。
    /// 优先读取 Data/build-info.json；缺失时尝试从仓库 git 元信息读取，再缺失则显示「—」。
    /// </summary>
    public class DeploymentInfoService
    {
        public static string BaseDir { get; set; } = "";
        private readonly DateTime _serverStartTime = DateTime.Now;
        private BuildInfo? _build;
        private bool _read;

        public DateTime ServerStartTime => _serverStartTime;

        private string BuildInfoPath => Path.Combine(BaseDir, "Data", "build-info.json");

        public BuildInfo GetBuild()
        {
            if (!_read)
            {
                _read = true;
                try
                {
                    if (File.Exists(BuildInfoPath))
                    {
                        var text = File.ReadAllText(BuildInfoPath);
                        _build = JsonSerializer.Deserialize<BuildInfo>(text);
                    }
                    else
                    {
                        _build = ReadFromGit();
                    }
                }
                catch
                {
                    _build = null;
                }
            }
            return _build ?? new BuildInfo();
        }

        private static BuildInfo ReadFromGit()
        {
            if (string.IsNullOrEmpty(BaseDir))
                return new BuildInfo();
            try
            {
                var commit = RunGit("rev-parse", "--short=12", "HEAD");
                var commitTime = RunGit("log", "-1", "--format=%cI");
                var branch = RunGit("rev-parse", "--abbrev-ref", "HEAD");
                if (string.IsNullOrEmpty(commit) && string.IsNullOrEmpty(branch))
                    return new BuildInfo();
                return new BuildInfo
                {
                    Branch = branch ?? "—",
                    Commit = commit ?? "—",
                    CommitTime = string.IsNullOrEmpty(commitTime) ? "—" : commitTime,
                };
            }
            catch
            {
                return new BuildInfo();
            }
        }

        private static string RunGit(params string[] args)
        {
            var psi = new ProcessStartInfo("git")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            psi.ArgumentList.Add("-C");
            psi.ArgumentList.Add(BaseDir);
            foreach (var a in args) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p is null) return "";
            var output = p.StandardOutput.ReadToEnd().Trim();
            if (!p.WaitForExit(3000)) p.Kill();
            return output;
        }

        public record BuildInfo
        {
            public string Branch { get; set; } = "—";
            public string Commit { get; set; } = "—";
            public string CommitTime { get; set; } = "—";
        }
    }
}
