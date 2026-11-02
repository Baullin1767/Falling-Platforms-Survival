using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public sealed class YGRewardedBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue - 2;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != UnityEditor.BuildTarget.WebGL) return;
            var path = Path.Combine(report.summary.outputPath, "index.html");
            var html = File.ReadAllText(path);
            const string anchor = "function RewardedAdvShow(id)";
            if (!html.Contains(anchor) || !html.Contains("ygGameInstance.SendMessage"))
                throw new BuildFailedException("YG template changed: cannot install tagged rewarded callbacks.");
            html = html.Replace(anchor, File.ReadAllText("Assets/Integrations/PluginYG/Rewarded.js.txt") + "\n" + anchor);
            File.WriteAllText(path, html);
        }
    }
}
