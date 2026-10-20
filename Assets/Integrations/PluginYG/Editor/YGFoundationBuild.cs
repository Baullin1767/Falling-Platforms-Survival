using System;
using System.IO;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace FallingPlatformsSurvival.Integrations.Editor
{
    // The official Storage module maps read failures to NO_DATA. Add a separate success flag
    // to the generated HTML, without editing or relocating vendor files.
    public sealed class YGFoundationBuild : IPostprocessBuildWithReport
    {
        public int callbackOrder => int.MaxValue;
        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != UnityEditor.BuildTarget.WebGL) return;
            string path = Path.Combine(report.summary.outputPath, "index.html");
            string html = File.ReadAllText(path);
            const string start = "function LoadCloud() {";
            const string success = "player.getData([\"saves\"]).then(data => {";
            const string final = "function Final(res) {\n            cloudSaves = res;";
            html = html.Replace("\r\n", "\n");
            if (!html.Contains(start) || !html.Contains(success) || !html.Contains(final))
                throw new BuildFailedException("YG Storage template changed: foundation cannot verify cloud reads. Update YGFoundationBuild before publishing.");
            html = html.Replace(start, "var fpsCloudLoadState = 0;\n" + start + "\n    fpsCloudLoadState = 0;\n    var fpsReadOK = false;");
            html = html.Replace(success, success + "\n                try {\n                    if (data.saves) {\n                        const parsed = JSON.parse(data.saves[0]);\n                        fpsReadOK = parsed !== null && typeof parsed === 'object' && !Array.isArray(parsed);\n                    } else { fpsReadOK = true; }\n                } catch (e) { fpsReadOK = false; }");
            html = html.Replace(final, "function Final(res) {\n            fpsCloudLoadState = fpsReadOK ? 1 : -1;\n            cloudSaves = res;");
            File.WriteAllText(path, html);
        }
    }
}
