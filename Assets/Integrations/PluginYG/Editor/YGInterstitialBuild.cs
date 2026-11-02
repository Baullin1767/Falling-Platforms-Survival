using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public sealed class YGInterstitialBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue - 1;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != UnityEditor.BuildTarget.WebGL) return;
            var path = Path.Combine(report.summary.outputPath, "index.html");
            var html = File.ReadAllText(path);
            const string anchor = "function InterAdvShow()";
            if (!html.Contains(anchor) || !html.Contains("ygGameInstance.SendMessage"))
                throw new BuildFailedException("YG template changed: cannot install tagged interstitial callbacks.");
            html = html.Replace(anchor, File.ReadAllText("Assets/Integrations/PluginYG/Interstitial.js.txt") + "\n" + anchor);
            File.WriteAllText(path, html);
        }
    }
}
