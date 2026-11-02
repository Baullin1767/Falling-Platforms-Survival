using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public sealed class YGLeaderboardBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue - 3;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != UnityEditor.BuildTarget.WebGL) return;
            var path = Path.Combine(report.summary.outputPath, "index.html");
            var html = File.ReadAllText(path);
            const string anchor = "function SetLeaderboard(name, score, extraData)";
            if (!html.Contains(anchor) || !html.Contains("ygGameInstance.SendMessage"))
                throw new BuildFailedException("YG template changed: cannot install tagged leaderboard bridge.");
            html = html.Replace(anchor, File.ReadAllText("Assets/Integrations/PluginYG/Leaderboard.js.txt") + "\n" + anchor);
            File.WriteAllText(path, html);
        }
    }
}
