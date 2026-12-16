using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace QuestBuild
{
    /// <summary>
    /// CI build entry point for the Meta Quest APK.
    /// Based on GameCI's example build script
    /// (https://github.com/game-ci/documentation/blob/main/example/BuildScript.cs),
    /// extended with a "-questXr" switch that enables the OpenXR loader and the
    /// Meta Quest support feature for the Android build only.
    /// </summary>
    public static class QuestBuildScript
    {
        private static readonly string[] Secrets =
            {"androidKeystorePass", "androidKeyaliasName", "androidKeyaliasPass"};

        public static void Build()
        {
            Dictionary<string, string> options = GetValidatedOptions();

            try
            {
                if (!options.ContainsKey("questXr"))
                    throw new BuildFailedException(
                        "Missing -questXr. Refusing to publish a non-XR Android build as Quest.");

                if (!Enum.TryParse(options["buildTarget"], out BuildTarget buildTarget) ||
                    buildTarget != BuildTarget.Android)
                    throw new BuildFailedException(
                        "-questXr is only supported with -buildTarget Android.");

                ConfigureQuestXr();

                if (options.TryGetValue("buildVersion", out string buildVersion) &&
                    buildVersion != "none")
                {
                    PlayerSettings.bundleVersion = buildVersion;
                    PlayerSettings.macOS.buildNumber = buildVersion;
                }

                if (options.TryGetValue("androidVersionCode", out string versionCode) &&
                    versionCode != "0")
                {
                    if (!int.TryParse(versionCode, out int parsedVersionCode) ||
                        parsedVersionCode <= 0)
                        throw new BuildFailedException(
                            $"Invalid -androidVersionCode '{versionCode}'.");
                    PlayerSettings.Android.bundleVersionCode = parsedVersionCode;
                }

                ApplyAndroidKeystore(options);

                if (options.TryGetValue("androidTargetSdkVersion", out string targetSdk) &&
                    !string.IsNullOrEmpty(targetSdk))
                {
                    if (!Enum.TryParse(targetSdk, out AndroidSdkVersions sdk))
                    {
                        Debug.LogWarning(
                            $"Failed to parse -androidTargetSdkVersion '{targetSdk}'; using AndroidApiLevelAuto.");
                        sdk = AndroidSdkVersions.AndroidApiLevelAuto;
                    }
                    PlayerSettings.Android.targetSdkVersion = sdk;
                }

                EditorUserBuildSettings.buildAppBundle =
                    options["customBuildPath"].EndsWith(".aab", StringComparison.OrdinalIgnoreCase);
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

                int buildSubtarget = 0;
#if UNITY_2021_2_OR_NEWER
                if (options.TryGetValue("standaloneBuildSubtarget", out string subtargetValue) &&
                    Enum.TryParse(subtargetValue, out StandaloneBuildSubtarget subtarget))
                    buildSubtarget = (int)subtarget;
#endif

                Build(buildTarget, buildSubtarget, options["customBuildPath"]);
            }
            catch (Exception e)
            {
                Debug.LogError($"[QuestBuild] Build failed: {e}");
                EditorApplication.Exit(104);
                throw;
            }
        }

        /// <summary>
        /// Builds all three CI targets from a single GameCI activation:
        ///   - WebGL in a child Unity process (Unity cannot switch build targets
        ///     in one batchmode invocation), using a copy of the project so the
        ///     child does not contend for the parent's project lock;
        ///   - Android (plain) and Quest (XR enabled) in this editor process,
        ///     both on the Android build target.
        /// </summary>
        public static void BuildAll()
        {
            Dictionary<string, string> options = GetValidatedOptions();

            try
            {
                string projectRoot = GetProjectRoot();
                string androidApk = Path.Combine(projectRoot, "build/Android/gemini-android.apk");
                string questApk = Path.Combine(projectRoot, "build/Android/gemini-quest.apk");

                Directory.CreateDirectory(Path.GetDirectoryName(androidApk));
                if (File.Exists(androidApk)) File.Delete(androidApk);
                if (File.Exists(questApk)) File.Delete(questApk);

                // WebGL has its own build target, so it needs a separate Unity process.
                ReleaseMemory();
                BuildWebGLInChildProcess(projectRoot);

                ApplyVersionSettings(options);
                ApplyAndroidKeystore(options);
                EditorUserBuildSettings.buildAppBundle = false;
                EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
                    throw new BuildFailedException(
                        "BuildAll expects the editor to be started with -buildTarget Android " +
                        $"(active: {EditorUserBuildSettings.activeBuildTarget}).");

                Console.WriteLine("[BuildAll] Building Android APK...");
                if (!BuildOne(BuildTarget.Android, androidApk) || !File.Exists(androidApk))
                    throw new BuildFailedException("Android build failed.");
                ReleaseMemory();

                Console.WriteLine("[BuildAll] Configuring Quest XR and building Quest APK...");
                ConfigureQuestXr();
                if (!BuildOne(BuildTarget.Android, questApk) || !File.Exists(questApk))
                    throw new BuildFailedException("Quest build failed.");
                ReleaseMemory();

                Console.WriteLine("[BuildAll] All builds completed successfully.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[BuildAll] Build failed: {e}");
                EditorApplication.Exit(104);
                throw;
            }
        }

        /// <summary>
        /// Entry point for the WebGL child Unity process launched by BuildAll.
        /// Started with -buildTarget WebGL on a copy of the project.
        /// </summary>
        public static void BuildWebGLChild()
        {
            try
            {
                if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL)
                    throw new BuildFailedException(
                        "WebGL child build must be started with -buildTarget WebGL " +
                        $"(active: {EditorUserBuildSettings.activeBuildTarget}).");

                string output = Environment.GetEnvironmentVariable("GEMINI_WEBGL_OUTPUT");
                if (string.IsNullOrEmpty(output))
                    output = Path.Combine(GetProjectRoot(), "build/WebGL/gemini-webgl");

                string parentDir = Path.GetDirectoryName(output);
                if (!string.IsNullOrEmpty(parentDir))
                    Directory.CreateDirectory(parentDir);
                if (Directory.Exists(output))
                    Directory.Delete(output, true);

                Console.WriteLine($"[BuildAll] Building WebGL into {output}...");
                if (!BuildOne(BuildTarget.WebGL, output) || !Directory.Exists(output))
                    throw new BuildFailedException("WebGL build failed.");

                Console.WriteLine("[BuildAll] WebGL build succeeded.");
                EditorApplication.Exit(0);
            }
            catch (Exception e)
            {
                Debug.LogError($"[BuildAll] WebGL child build failed: {e}");
                EditorApplication.Exit(104);
            }
        }

        private static void BuildWebGLInChildProcess(string projectRoot)
        {
            string copyRoot = Path.Combine(Path.GetTempPath(), "gemini-webgl-project");
            string webglOutput = Path.Combine(projectRoot, "build/WebGL/gemini-webgl");
            string webglParent = Path.GetDirectoryName(webglOutput);
            if (!string.IsNullOrEmpty(webglParent))
                Directory.CreateDirectory(webglParent);

            Console.WriteLine($"[BuildAll] Preparing WebGL project copy at {copyRoot}...");
            RunProcess(
                "/bin/bash",
                $"-c \"rm -rf '{copyRoot}' && mkdir -p '{copyRoot}' && " +
                $"cp -a '{projectRoot}/Assets' '{projectRoot}/Packages' '{projectRoot}/ProjectSettings' '{copyRoot}/' && " +
                $"if [ -d '{projectRoot}/Library/PackageCache' ]; then mkdir -p '{copyRoot}/Library' && cp -a '{projectRoot}/Library/PackageCache' '{copyRoot}/Library/'; fi\"",
                null,
                "project copy");

            string unityExe = EditorApplication.applicationPath;
            if (string.IsNullOrEmpty(unityExe) || !File.Exists(unityExe))
                unityExe = "/opt/unity/Editor/Unity";
            if (!File.Exists(unityExe))
                throw new BuildFailedException($"Could not locate the Unity editor executable ({unityExe}).");

            string arguments =
                "-batchmode -quit" +
                $" -projectPath \"{copyRoot}\"" +
                " -buildTarget WebGL" +
                " -executeMethod QuestBuild.QuestBuildScript.BuildWebGLChild" +
                " -logFile /dev/stdout";

            Console.WriteLine($"[BuildAll] Starting child Unity for WebGL: {unityExe} {arguments}");
            var environment = new Dictionary<string, string>
            {
                {"GEMINI_WEBGL_OUTPUT", webglOutput},
            };
            int exitCode = RunProcess(unityExe, arguments, environment, "WebGL child build");

            try
            {
                RunProcess("/bin/bash", $"-c \"rm -rf '{copyRoot}'\"", null, "project copy cleanup");
            }
            catch (Exception cleanupError)
            {
                Debug.LogWarning($"[BuildAll] Could not remove {copyRoot}: {cleanupError.Message}");
            }

            if (exitCode != 0 || !Directory.Exists(webglOutput))
                throw new BuildFailedException($"WebGL child build failed (exit {exitCode}).");
        }

        private static bool BuildOne(BuildTarget target, string outputPath)
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                target = target,
                locationPathName = outputPath,
                options = BuildOptions.None,
            };

            BuildSummary summary = BuildPipeline.BuildPlayer(buildPlayerOptions).summary;
            ReportSummary(summary);
            return summary.result == BuildResult.Succeeded;
        }

        private static void ApplyVersionSettings(Dictionary<string, string> options)
        {
            if (options.TryGetValue("buildVersion", out string buildVersion) && buildVersion != "none")
            {
                PlayerSettings.bundleVersion = buildVersion;
                PlayerSettings.macOS.buildNumber = buildVersion;
            }

            if (options.TryGetValue("androidVersionCode", out string versionCode) && versionCode != "0")
            {
                if (!int.TryParse(versionCode, out int parsedVersionCode) || parsedVersionCode <= 0)
                    throw new BuildFailedException($"Invalid -androidVersionCode '{versionCode}'.");
                PlayerSettings.Android.bundleVersionCode = parsedVersionCode;
            }

            if (options.TryGetValue("androidTargetSdkVersion", out string targetSdk) &&
                !string.IsNullOrEmpty(targetSdk))
            {
                if (!Enum.TryParse(targetSdk, out AndroidSdkVersions sdk))
                {
                    Debug.LogWarning(
                        $"Failed to parse -androidTargetSdkVersion '{targetSdk}'; using AndroidApiLevelAuto.");
                    sdk = AndroidSdkVersions.AndroidApiLevelAuto;
                }
                PlayerSettings.Android.targetSdkVersion = sdk;
            }
        }

        private static string GetProjectRoot()
        {
            DirectoryInfo projectDir = Directory.GetParent(Application.dataPath);
            return projectDir != null ? projectDir.FullName : Directory.GetCurrentDirectory();
        }

        private static void ReleaseMemory()
        {
            EditorUtility.UnloadUnusedAssetsImmediate();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
        }

        private static int RunProcess(
            string fileName,
            string arguments,
            Dictionary<string, string> environment,
            string label)
        {
            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = fileName,
                Arguments = arguments,
                UseShellExecute = false,
            };

            if (environment != null)
            {
                foreach (KeyValuePair<string, string> pair in environment)
                    startInfo.EnvironmentVariables[pair.Key] = pair.Value;
            }

            using (System.Diagnostics.Process process = System.Diagnostics.Process.Start(startInfo))
            {
                if (process == null)
                    throw new BuildFailedException($"Could not start process for {label}.");
                process.WaitForExit();
                Console.WriteLine($"[BuildAll] {label} exited with code {process.ExitCode}.");
                return process.ExitCode;
            }
        }

        /// <summary>
        /// Enables the OpenXR loader and Meta Quest features for the Android build.
        /// Public so it can be smoke-tested with -executeMethod.
        /// The changes live only in the build workspace; the committed XR assets are untouched.
        /// </summary>
        public static void ConfigureQuestXr()
        {
            const BuildTargetGroup group = BuildTargetGroup.Android;

            XRGeneralSettingsPerBuildTarget perTarget = LoadOrCreatePerBuildTargetSettings();

            if (!perTarget.HasSettingsForBuildTarget(group))
                perTarget.CreateDefaultSettingsForBuildTarget(group);

            if (!perTarget.HasManagerSettingsForBuildTarget(group))
                perTarget.CreateDefaultManagerSettingsForBuildTarget(group);

            EditorUtility.SetDirty(perTarget);

            XRGeneralSettings generalSettings = perTarget.SettingsForBuildTarget(group);
            if (generalSettings == null)
                throw new BuildFailedException("XR Plug-in Management has no Android settings.");

            generalSettings.InitManagerOnStart = true;
            EditorUtility.SetDirty(generalSettings);

            XRManagerSettings manager = generalSettings.Manager;
            if (manager == null)
                throw new BuildFailedException("XR Plug-in Management has no Android loader manager.");

            const string openXrLoaderName = "UnityEngine.XR.OpenXR.OpenXRLoader";

            if (!manager.activeLoaders.Any(loader => loader is OpenXRLoader))
            {
                if (!XRPackageMetadataStore.AssignLoader(manager, openXrLoaderName, group))
                    throw new BuildFailedException($"Failed to assign {openXrLoaderName} for Android.");
            }

            if (!manager.activeLoaders.Any(loader => loader is OpenXRLoader))
                throw new BuildFailedException($"{openXrLoaderName} is not active for Android after assignment.");

            OpenXRSettings openXr = OpenXRSettings.GetSettingsForBuildTargetGroup(group);
            if (openXr == null)
                throw new BuildFailedException(
                    "OpenXR Android settings not found. Verify " +
                    "Assets/XR/Settings/OpenXR Package Settings.asset and EditorBuildSettings.");

            EnableFeature<MetaQuestFeature>(openXr);
            EnableFeature<OculusTouchControllerProfile>(openXr);
            EnableFeature<MetaQuestTouchPlusControllerProfile>(openXr);
            EnableFeature<MetaQuestTouchProControllerProfile>(openXr);

            VerifyQuestTargetDevices(openXr.GetFeature<MetaQuestFeature>());

            openXr.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced;
            EditorUtility.SetDirty(openXr);
            AssetDatabase.SaveAssets();

            ValidatePlayerSettingsForQuest();

            Debug.Log(
                "[QuestBuild] Android XR configured: " +
                $"loader={openXrLoaderName}, " +
                $"MetaQuest={openXr.GetFeature<MetaQuestFeature>().enabled}, " +
                $"OculusTouch={openXr.GetFeature<OculusTouchControllerProfile>().enabled}, " +
                $"TouchPlus={openXr.GetFeature<MetaQuestTouchPlusControllerProfile>().enabled}, " +
                $"TouchPro={openXr.GetFeature<MetaQuestTouchProControllerProfile>().enabled}");
        }

        private static XRGeneralSettingsPerBuildTarget LoadOrCreatePerBuildTargetSettings()
        {
            if (EditorBuildSettings.TryGetConfigObject(
                    XRGeneralSettings.settingsKey,
                    out XRGeneralSettingsPerBuildTarget settings) &&
                settings != null)
                return settings;

            const string assetPath = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";

            settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(assetPath);

            if (settings == null)
            {
                string[] guids = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget");
                if (guids.Length > 0)
                    settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(
                        AssetDatabase.GUIDToAssetPath(guids[0]));
            }

            if (settings == null)
                throw new BuildFailedException($"Missing {assetPath}. Commit the XR Plug-in Management asset.");

            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, settings, true);
            return settings;
        }

        private static void EnableFeature<T>(OpenXRSettings settings) where T : OpenXRFeature
        {
            T feature = settings.GetFeature<T>();
            if (feature == null)
                throw new BuildFailedException(
                    $"OpenXR feature {typeof(T).FullName} not found in Android settings.");
            feature.enabled = true;
        }

        private static void VerifyQuestTargetDevices(MetaQuestFeature quest)
        {
            if (quest == null)
                throw new BuildFailedException("Meta Quest Support feature not found.");

            // Read-only check; targetDevices is internal in MetaQuestFeature.
            var serialized = new SerializedObject(quest);
            SerializedProperty devices = serialized.FindProperty("targetDevices");

            if (devices == null || !devices.isArray)
                return; // Internal layout changed; rely on the package's own validation.

            for (int i = 0; i < devices.arraySize; i++)
            {
                SerializedProperty enabled = devices
                    .GetArrayElementAtIndex(i)
                    .FindPropertyRelative("enabled");
                if (enabled != null && enabled.boolValue)
                    return;
            }

            throw new BuildFailedException(
                "Meta Quest Support has no target devices enabled. Enable at least one in " +
                "Project Settings > XR Plug-in Management > OpenXR > Android.");
        }

        private static void ValidatePlayerSettingsForQuest()
        {
            if (PlayerSettings.Android.targetArchitectures == AndroidArchitecture.None ||
                (PlayerSettings.Android.targetArchitectures & ~AndroidArchitecture.ARM64) != 0)
                throw new BuildFailedException("Quest/OpenXR requires Android ARM64 only.");

            if (PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) !=
                ScriptingImplementation.IL2CPP)
                throw new BuildFailedException("Quest/OpenXR requires IL2CPP.");

            GraphicsDeviceType[] apis = PlayerSettings.GetGraphicsAPIs(BuildTarget.Android);
            if (apis.Length == 0 || apis[0] != GraphicsDeviceType.Vulkan)
                throw new BuildFailedException("Quest build requires Vulkan as the first Android graphics API.");

            if (PlayerSettings.defaultInterfaceOrientation != UIOrientation.AutoRotation ||
                !PlayerSettings.allowedAutorotateToLandscapeLeft)
                throw new BuildFailedException(
                    "Quest requires AutoRotation with landscape-left allowed.");

            if (PlayerSettings.Android.minSdkVersion < AndroidSdkVersions.AndroidApiLevel26)
                throw new BuildFailedException("OpenXR requires Android API 26 or newer.");

            if (PlayerSettings.colorSpace != ColorSpace.Linear)
                throw new BuildFailedException("OpenXR with OpenGLES3 requires Linear color space.");

            if (PlayerSettings.Android.applicationEntry != AndroidApplicationEntry.GameActivity)
                Debug.LogWarning(
                    "[QuestBuild] Android application entry is not GameActivity; " +
                    "GameActivity is recommended for Quest.");
        }

        private static void ApplyAndroidKeystore(Dictionary<string, string> options)
        {
            if (!options.TryGetValue("androidKeystoreName", out string keystoreName) ||
                string.IsNullOrEmpty(keystoreName))
                throw new BuildFailedException("Missing -androidKeystoreName (keystore secrets not configured?).");

            DirectoryInfo projectDir = Directory.GetParent(Application.dataPath);
            string projectRoot = projectDir != null ? projectDir.FullName : Directory.GetCurrentDirectory();

            string keystorePath = Path.IsPathRooted(keystoreName)
                ? keystoreName
                : Path.Combine(projectRoot, keystoreName);

            if (!File.Exists(keystorePath))
                throw new BuildFailedException(
                    $"Android keystore not found at '{keystorePath}'. Check ANDROID_KEYSTORE_BASE64.");

            PlayerSettings.Android.useCustomKeystore = true;
            PlayerSettings.Android.keystoreName = keystoreName;

            if (options.TryGetValue("androidKeystorePass", out string keystorePass) &&
                !string.IsNullOrEmpty(keystorePass))
                PlayerSettings.Android.keystorePass = keystorePass;
            else
                throw new BuildFailedException("Missing androidKeystorePass.");

            if (options.TryGetValue("androidKeyaliasName", out string keyaliasName) &&
                !string.IsNullOrEmpty(keyaliasName))
                PlayerSettings.Android.keyaliasName = keyaliasName;
            else
                throw new BuildFailedException("Missing androidKeyaliasName.");

            if (options.TryGetValue("androidKeyaliasPass", out string keyaliasPass) &&
                !string.IsNullOrEmpty(keyaliasPass))
                PlayerSettings.Android.keyaliasPass = keyaliasPass;
            else
                throw new BuildFailedException("Missing androidKeyaliasPass.");
        }

        private static void Build(BuildTarget buildTarget, int buildSubtarget, string filePath)
        {
            string[] scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            var buildPlayerOptions = new BuildPlayerOptions
            {
                scenes = scenes,
                target = buildTarget,
                locationPathName = filePath,
#if UNITY_2021_2_OR_NEWER
                subtarget = buildSubtarget,
#endif
            };

            BuildSummary summary = BuildPipeline.BuildPlayer(buildPlayerOptions).summary;
            ReportSummary(summary);
            ExitWithResult(summary.result);
        }

        private static Dictionary<string, string> GetValidatedOptions()
        {
            ParseCommandLineArguments(out Dictionary<string, string> options);

            if (!options.TryGetValue("projectPath", out string _))
            {
                Console.WriteLine("Missing argument -projectPath");
                EditorApplication.Exit(110);
            }

            if (options.TryGetValue("activeBuildProfile", out string activeProfile) &&
                !string.IsNullOrEmpty(activeProfile))
            {
                Console.WriteLine("Build profiles are not supported by this pipeline.");
                EditorApplication.Exit(122);
            }

            if (options.TryGetValue("customBuildProfile", out string customProfile) &&
                !string.IsNullOrEmpty(customProfile))
            {
                Console.WriteLine("Build profiles are not supported by this pipeline.");
                EditorApplication.Exit(122);
            }

            if (options.TryGetValue("buildTarget", out string buildTarget))
            {
                if (!Enum.IsDefined(typeof(BuildTarget), buildTarget ?? string.Empty))
                {
                    Console.WriteLine($"{buildTarget} is not a defined {nameof(BuildTarget)}");
                    EditorApplication.Exit(121);
                }
            }
            else
            {
                Console.WriteLine("Missing argument -buildTarget");
                EditorApplication.Exit(120);
            }

            if (!options.TryGetValue("customBuildPath", out string _))
            {
                Console.WriteLine("Missing argument -customBuildPath");
                EditorApplication.Exit(130);
            }

            const string defaultCustomBuildName = "TestBuild";
            if (!options.TryGetValue("customBuildName", out string customBuildName) ||
                customBuildName == "")
            {
                Console.WriteLine($"Missing or invalid -customBuildName, defaulting to {defaultCustomBuildName}.");
                options["customBuildName"] = defaultCustomBuildName;
            }

            return options;
        }

        private static void ParseCommandLineArguments(out Dictionary<string, string> providedArguments)
        {
            providedArguments = new Dictionary<string, string>();
            string[] args = Environment.GetCommandLineArgs();

            Console.WriteLine(
                "\n###########################\n" +
                "#    Parsing settings     #\n" +
                "###########################\n");

            for (int current = 0, next = 1; current < args.Length; current++, next++)
            {
                if (!args[current].StartsWith("-"))
                    continue;

                string flag = args[current].TrimStart('-');
                bool flagHasValue = next < args.Length && !args[next].StartsWith("-");
                string value = flagHasValue ? args[next] : "";

                bool secret = Secrets.Contains(flag);
                string displayValue = secret ? "*HIDDEN*" : "\"" + value + "\"";

                Console.WriteLine($"Found flag \"{flag}\" with value {displayValue}.");

                // Indexer tolerates duplicate flags; Add would throw.
                providedArguments[flag] = value;
            }
        }

        private static void ReportSummary(BuildSummary summary)
        {
            Console.WriteLine(
                "\n###########################\n" +
                "#      Build results      #\n" +
                "###########################\n" +
                $"Duration: {summary.totalTime}\n" +
                $"Warnings: {summary.totalWarnings}\n" +
                $"Errors: {summary.totalErrors}\n" +
                $"Size: {summary.totalSize} bytes\n");
        }

        private static void ExitWithResult(BuildResult result)
        {
            switch (result)
            {
                case BuildResult.Succeeded:
                    Console.WriteLine("Build succeeded!");
                    EditorApplication.Exit(0);
                    break;
                case BuildResult.Failed:
                    Console.WriteLine("Build failed!");
                    EditorApplication.Exit(101);
                    break;
                case BuildResult.Cancelled:
                    Console.WriteLine("Build cancelled!");
                    EditorApplication.Exit(102);
                    break;
                default:
                    Console.WriteLine("Build result is unknown!");
                    EditorApplication.Exit(103);
                    break;
            }
        }
    }
}
