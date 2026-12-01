using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace IdleGame.EditorTools
{
    /// <summary>
    /// 명령줄(Unity CLI)에서 부르는 빌드 명령.
    /// 예: unity build Game --target iOS --execute-method IdleGame.EditorTools.BuildCommands.BuildIOSSimulator -o Builds/iOS-Simulator
    /// 결과물은 Xcode 프로젝트이고, 이후 Xcode(xcodebuild)로 앱을 만든다.
    /// </summary>
    public static class BuildCommands
    {
        // 테스트용 임시 번들 ID. 정식 값은 Q25에서 정한다 (스토어에 등록한 뒤에는 바꿀 수 없음).
        const string TemporaryBundleId = "com.sungwon02.idle";

        /// <summary>맥의 iOS 시뮬레이터용 (Apple Silicon 맥이므로 ARM64).</summary>
        public static void BuildIOSSimulator() => BuildIOS(iOSSdkVersion.SimulatorSDK, "Builds/iOS-Simulator");

        /// <summary>실제 아이폰용. 서명은 Xcode 단계에서 개인 팀으로 한다.</summary>
        public static void BuildIOSDevice() => BuildIOS(iOSSdkVersion.DeviceSDK, "Builds/iOS-Device");

        static void BuildIOS(iOSSdkVersion sdk, string defaultOutput)
        {
            string output = GetArg("-buildOutput") ?? defaultOutput;

            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.iOS, TemporaryBundleId);
            // 시뮬레이터·기기 설정은 빌드할 때만 바꾸고 끝나면 되돌린다 (ProjectSettings.asset이 빌드마다 바뀌지 않게)
            var previousSdk = PlayerSettings.iOS.sdkVersion;
            PlayerSettings.iOS.sdkVersion = sdk;
            if (sdk == iOSSdkVersion.SimulatorSDK)
                PlayerSettings.iOS.simulatorSdkArchitecture = AppleMobileArchitectureSimulator.ARM64;

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.iOS,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[BuildCommands] iOS {sdk} 빌드 결과: {report.summary.result}, 출력: {output}");

            PlayerSettings.iOS.sdkVersion = previousSdk;
            AssetDatabase.SaveAssets();

            // 실패하면 0이 아닌 종료 코드로 끝내서 명령줄에서 실패를 알 수 있게 한다.
            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        static string GetArg(string name)
        {
            string[] args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
        }
    }
}
