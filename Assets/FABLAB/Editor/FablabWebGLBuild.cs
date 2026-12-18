// Version WebGL de la visite du FABLAB.
// Menu : FABLAB > Construire la version WebGL (et l'ouvrir)
// Prérequis : module "WebGL Build Support" installé via Unity Hub (Installs > ⚙ > Add modules).
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class FablabWebGLBuild
{
    static readonly string[] Scenes =
    {
        "Assets/FABLAB/Scenes/Salle2_FABLAB.unity",
        "Assets/FABLAB/Scenes/Salle_FABLAB.unity",
    };
    const string Dossier = "Builds/WebGL_FABLAB";

    // Met les deux salles dans les Build Settings (nécessaire pour passer de l'une à l'autre avec 1 / 2)
    public static void EnregistrerScenes()
    {
        var list = EditorBuildSettings.scenes.ToList();
        foreach (var s in Scenes)
            if (File.Exists(s) && !list.Any(x => x.path == s))
                list.Add(new EditorBuildSettingsScene(s, true));
        EditorBuildSettings.scenes = list.ToArray();
    }

    [MenuItem("FABLAB/Construire la version WebGL (et l'ouvrir)")]
    public static void Build()
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.WebGL, BuildTarget.WebGL))
        {
            EditorUtility.DisplayDialog("WebGL non installé",
                "Le module « WebGL Build Support » n'est pas installé.\n\nUnity Hub > Installs > roue dentée de la version 6000.6.11f1 > Add modules > cocher WebGL Build Support, puis relancer Unity.",
                "OK");
            return;
        }
        if (!EditorSceneManagerSaveIfNeeded()) return;

        if (!File.Exists(Scenes[0])) FablabRoomBuilder.Build();
        if (!File.Exists(Scenes[1])) FablabRoom2Builder.Build();
        EnregistrerScenes();

        PlayerSettings.productName = "Visite FABLAB";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true; // fonctionne sur n'importe quel serveur web
        PlayerSettings.WebGL.dataCaching = true;

        var options = new BuildPlayerOptions
        {
            scenes = Scenes.Where(File.Exists).ToArray(),
            locationPathName = Dossier,
            target = BuildTarget.WebGL,
            options = BuildOptions.AutoRunPlayer, // lance un petit serveur local et ouvre le navigateur
        };
        var report = BuildPipeline.BuildPlayer(options);
        if (report.summary.result == BuildResult.Succeeded)
            Debug.Log("[FABLAB] Version WebGL construite dans " + Path.GetFullPath(Dossier));
        else
            Debug.LogError("[FABLAB] Échec du build WebGL : " + report.summary.result);
    }

    static bool EditorSceneManagerSaveIfNeeded() =>
        UnityEditor.SceneManagement.EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
}
