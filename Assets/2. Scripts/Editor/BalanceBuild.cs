using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class BalanceBuild
{
    [MenuItem("LineTactics/밸런스 실험/전용 플레이어 빌드")]
    public static void Build()
    {
        string scale = Environment.GetEnvironmentVariable("LT_SCALE") ?? "1.5";
        if (scale != "1" && scale != "1.5" && scale != "2") throw new ArgumentException("LT_SCALE");
        string dir = Path.GetFullPath("Builds/Balance/" + scale);
        Directory.CreateDirectory(dir);
        var defines = scale == "1.5" ? new[] { "LT_BALANCE" }
            : new[] { "LT_BALANCE", scale == "1" ? "LT_SHORT" : "LT_LONG" };
        string path = Path.Combine(dir, "Balance.exe");
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
            scenes = new[] { "Assets/1. Scenes/RTS.unity" },
            target = BuildTarget.StandaloneWindows64, targetGroup = BuildTargetGroup.Standalone,
            subtarget = (int)StandaloneBuildSubtarget.Player,
            locationPathName = path, extraScriptingDefines = defines
        });
        if (report == null || report.summary.result != BuildResult.Succeeded)
            throw new Exception("실험용 플레이어 빌드 실패");
        Debug.Log("밸런스 실험용 빌드 완료 " + path);
    }
}
