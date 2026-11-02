using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    public sealed class YGPurchasesBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue - 4;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != UnityEditor.BuildTarget.WebGL) return;
            var path = Path.Combine(report.summary.outputPath, "index.html");
            var html = File.ReadAllText(path).Replace("\r\n", "\n");
            const string start = "function InitPayments(sendback) {", end = "function BuyPayments(id)";
            int first = html.IndexOf(start, System.StringComparison.Ordinal), last = html.IndexOf(end, System.StringComparison.Ordinal);
            if (first < 0 || last <= first || !html.Contains("ygGameInstance.SendMessage"))
                throw new BuildFailedException("YG Payments template changed; permanent purchase startup cannot be installed safely.");
            html = html.Substring(0, first) + File.ReadAllText("Assets/Integrations/PluginYG/Purchases.js.txt")
                + "\nfunction InitPayments(sendback) { return FPS_InitPayments(sendback); }\n\n" + html.Substring(last);
            File.WriteAllText(path, html);
        }
    }
}
