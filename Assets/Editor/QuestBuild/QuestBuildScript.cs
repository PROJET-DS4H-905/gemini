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
