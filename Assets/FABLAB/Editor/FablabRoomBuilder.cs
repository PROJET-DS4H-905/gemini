// Construit la salle FABLAB (4,5 m x 6 m) à partir des textures extraites des photos.
// Menu : FABLAB > Reconstruire la salle
// Repère : X = largeur (0 -> 4,5 m, mur Ouest -> mur Est), Z = longueur (0 -> 6 m, mur Sud -> mur Nord),
//          Y = hauteur. Le mur Nord porte la porte et le grand tableau blanc.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

[InitializeOnLoad]
public static class FablabRoomBuilder
{
    // ---------- Dimensions (modifiables) ----------
    const float Largeur = 4.5f;   // X
    const float Longueur = 6.0f;  // Z
    const float Hauteur = 2.50f;  // hauteur sous faux-plafond (estimée sur les photos, à confirmer)
    const float EpMur = 0.15f;

    const string Root = "Assets/FABLAB";
    const string TexDir = Root + "/Textures";
    const string MatDir = Root + "/Materials";
    const string ScenePath = Root + "/Scenes/Salle_FABLAB.unity";

    static Shader litShader;
    public static bool isURP, isHDRP;

    static FablabRoomBuilder()
    {
        // Première ouverture du projet : on génère la scène automatiquement.
        EditorApplication.delayCall += () =>
        {
            if (!File.Exists(ScenePath) && !EditorApplication.isPlayingOrWillChangePlaymode)
                Build();
        };
    }

    [MenuItem("FABLAB/Reconstruire la salle")]
    public static void Build()
    {
        DetectPipeline();
        PrepareTextures();
        Directory.CreateDirectory(MatDir);

        // ---------- Matériaux ----------
        var mMurCrepi = Mat("Mur_Crepi", new Color(0.97f, 0.97f, 0.96f), "Mur_Crepi_Albedo", "Mur_Crepi_Normal", 0.6f, 0.15f, 0.8f);
        var mMurBlanc = Mat("Mur_Blanc_Provisoire", new Color(0.95f, 0.95f, 0.95f), null, null, 1f, 0.1f);
        var mSol = Mat("Sol_Lino", Color.white, "Sol_Lino_Albedo", null, 0.8f, 0.45f);
        var mPlafond = Mat("Plafond_Dalles", Color.white, "Plafond_Dalle_Albedo", "Plafond_Dalle_Normal", 0.6f, 0.05f, 0.5f);
        var mPlinthe = Mat("Plinthe_Grise", new Color(0.62f, 0.63f, 0.65f), null, null, 1f, 0.35f);
        var mPVC = Mat("PVC_Blanc", new Color(0.93f, 0.93f, 0.92f), null, null, 1f, 0.5f);
        var mPorte = Mat("Porte_Grise", new Color(0.72f, 0.73f, 0.74f), null, null, 1f, 0.35f);
        var mMetal = Mat("Metal_Chrome", new Color(0.8f, 0.8f, 0.8f), null, null, 1f, 0.85f, 1f, 1f);
        var mTableau = Mat("Tableau_Blanc", Color.white, null, null, 1f, 0.9f);
        var mNoir = Mat("Plastique_Noir", new Color(0.05f, 0.05f, 0.05f), null, null, 1f, 0.4f);
        var mLedPanel = Mat("Dalle_LED", Color.white, null, null, 1f, 0.3f);
        SetEmission(mLedPanel, new Color(1f, 0.98f, 0.95f) * 2.5f);
        var mAffiche = Mat("Affiche_Porte", Color.white, "Porte_Affiche", null, 0f, 0.2f);
        var mPlateau = Mat("Plateau_Table", new Color(0.92f, 0.92f, 0.9f), null, null, 1f, 0.4f);
        var mPiedTable = Mat("Pied_Table_Bordeaux", new Color(0.35f, 0.07f, 0.1f), null, null, 1f, 0.5f, 0.6f);

        // ---------- Scène ----------
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var salle = new GameObject("FABLAB_Salle").transform;
        var structure = Child(salle, "Structure");
        var murs = Child(structure, "Murs");
        var equip = Child(salle, "Equipements_Fixes");
        var eclairage = Child(salle, "Eclairage");
        var mobilier = Child(salle, "Mobilier");
        var machines = Child(salle, "Machines"); // <- les machines MQTT viendront ici
        machines.position = Vector3.zero;

        float H = Hauteur, W = Largeur, L = Longueur, e = EpMur;

        // Sol et plafond
        Box("Sol", structure, new Vector3(W / 2, -0.05f, L / 2), new Vector3(W + 2 * e, 0.1f, L + 2 * e), mSol);
        Box("Faux_Plafond", structure, new Vector3(W / 2, H + 0.015f, L / 2), new Vector3(W, 0.03f, L), mPlafond);

        // Mur Ouest (radiateur, trappe) et Est (bureau, petit tableau) : crépi photographié
        Box("Mur_Ouest", murs, new Vector3(-e / 2, H / 2, L / 2), new Vector3(e, H, L + 2 * e), mMurCrepi);
        Box("Mur_Est", murs, new Vector3(W + e / 2, H / 2, L / 2), new Vector3(e, H, L + 2 * e), mMurCrepi);
        // Mur Sud : pas encore de photo -> blanc provisoire
        Box("Mur_Sud_Provisoire", murs, new Vector3(W / 2, H / 2, -e / 2), new Vector3(W, H, e), mMurBlanc);

        // Mur Nord avec ouverture de porte
        float px0 = 0.30f, pw = 0.93f, ph = 2.04f, px1 = px0 + pw;
        var nord = Child(murs, "Mur_Nord");
        Box("Nord_Gauche", nord, new Vector3(px0 / 2, H / 2, L + e / 2), new Vector3(px0, H, e), mMurCrepi);
        Box("Nord_Droite", nord, new Vector3((px1 + W) / 2, H / 2, L + e / 2), new Vector3(W - px1, H, e), mMurCrepi);
        Box("Nord_Imposte", nord, new Vector3(px0 + pw / 2, (ph + H) / 2, L + e / 2), new Vector3(pw, H - ph, e), mMurCrepi);

        // ---------- Porte ----------
        var porte = Child(equip, "Porte");
        float cadre = 0.05f;
        Box("Cadre_G", porte, new Vector3(px0 - cadre / 2, ph / 2, L - 0.01f), new Vector3(cadre, ph + cadre, 0.04f), mPorte);
        Box("Cadre_D", porte, new Vector3(px1 + cadre / 2, ph / 2, L - 0.01f), new Vector3(cadre, ph + cadre, 0.04f), mPorte);
        Box("Cadre_Haut", porte, new Vector3(px0 + pw / 2, ph + cadre / 2, L - 0.01f), new Vector3(pw + 2 * cadre, cadre, 0.04f), mPorte);
        Box("Battant", porte, new Vector3(px0 + pw / 2, ph / 2, L + 0.03f), new Vector3(pw, ph, 0.04f), mPorte);
        Box("Poignee", porte, new Vector3(px1 - 0.1f, 1.05f, L - 0.015f), new Vector3(0.12f, 0.02f, 0.02f), mMetal);
        Box("Plaque_Poignee", porte, new Vector3(px1 - 0.07f, 1.0f, L + 0.005f), new Vector3(0.04f, 0.2f, 0.01f), mMetal);
        Quad("Affiche", porte, new Vector3(px0 + pw / 2, 1.5f, L + 0.008f), new Vector2(0.21f, 0.30f), Vector3.back, mAffiche);

        // ---------- Grand tableau blanc interactif + vidéoprojecteur (mur Nord) ----------
        var tb = Child(equip, "Tableau_Interactif");
        float tx0 = 1.55f, tw = 2.0f, ty0 = 0.95f, th = 1.2f, tz = L - 0.02f;
        Box("Cadre", tb, new Vector3(tx0 + tw / 2, ty0 + th / 2, tz), new Vector3(tw + 0.04f, th + 0.04f, 0.03f), mPVC);
        Box("Surface", tb, new Vector3(tx0 + tw / 2, ty0 + th / 2, tz - 0.016f), new Vector3(tw, th, 0.005f), mTableau);
        Box("Bandeau_Noir", tb, new Vector3(tx0 + tw / 2, ty0 + th - 0.05f, tz - 0.02f), new Vector3(tw, 0.1f, 0.005f), mNoir);
        Box("Auget", tb, new Vector3(tx0 + tw / 2, ty0 - 0.03f, tz - 0.04f), new Vector3(tw, 0.03f, 0.08f), mPlinthe);
        Box("Capteur_Tableau", tb, new Vector3(tx0 + 0.75f, ty0 + th + 0.05f, tz - 0.03f), new Vector3(0.2f, 0.06f, 0.06f), mPVC);
        Box("Bras_Projecteur", tb, new Vector3(tx0 + 0.75f, H - 0.12f, L - 0.2f), new Vector3(0.12f, 0.08f, 0.4f), mPVC);
        Box("Videoprojecteur", tb, new Vector3(tx0 + 0.75f, H - 0.22f, L - 0.38f), new Vector3(0.37f, 0.13f, 0.36f), mPVC);
        Box("HP_Gauche", equip, new Vector3(1.35f, 2.15f, L - 0.07f), new Vector3(0.14f, 0.24f, 0.13f), mPVC);
        Box("HP_Droit", equip, new Vector3(3.80f, 2.15f, L - 0.07f), new Vector3(0.14f, 0.24f, 0.13f), mPVC);

        // Coffret électrique + gaines verticales (angle Nord-Est)
        var coffret = Child(equip, "Coffret_Electrique");
        Box("Caisson", coffret, new Vector3(4.05f, 1.32f, L - 0.13f), new Vector3(0.5f, 0.5f, 0.26f), mPVC);
        Box("Tablette", coffret, new Vector3(4.05f, 1.07f, L - 0.30f), new Vector3(0.5f, 0.02f, 0.3f), mPVC);
        Box("Gaine_1", equip, new Vector3(4.05f, (1.57f + H) / 2, L - 0.05f), new Vector3(0.08f, H - 1.57f, 0.08f), mPVC);
        Box("Gaine_2", equip, new Vector3(4.40f, (1.17f + H) / 2, L - 0.05f), new Vector3(0.08f, H - 1.17f, 0.08f), mPVC);

        // Goulottes électriques (Est et Ouest) et plinthes
        Box("Goulotte_Est", equip, new Vector3(W - 0.03f, 1.10f, L / 2), new Vector3(0.06f, 0.13f, L), mPVC);
        Box("Goulotte_Ouest", equip, new Vector3(0.03f, 0.95f, L / 2), new Vector3(0.06f, 0.13f, L), mPVC);
        for (int i = 0; i < 4; i++)
        {
            Box("Prise_Est_" + i, equip, new Vector3(W - 0.065f, 1.10f, 1.2f + i * 1.3f), new Vector3(0.01f, 0.07f, 0.13f), mPlinthe);
            Box("Prise_Ouest_" + i, equip, new Vector3(0.065f, 0.95f, 1.2f + i * 1.3f), new Vector3(0.01f, 0.07f, 0.13f), mPlinthe);
        }
        var plinthes = Child(equip, "Plinthes");
        Box("Plinthe_Est", plinthes, new Vector3(W - 0.006f, 0.04f, L / 2), new Vector3(0.012f, 0.08f, L), mPlinthe);
        Box("Plinthe_Ouest", plinthes, new Vector3(0.006f, 0.04f, L / 2), new Vector3(0.012f, 0.08f, L), mPlinthe);
        Box("Plinthe_Nord_G", plinthes, new Vector3((px0 - cadre) / 2, 0.04f, L - 0.006f), new Vector3(px0 - cadre, 0.08f, 0.012f), mPlinthe);
        Box("Plinthe_Nord_D", plinthes, new Vector3((px1 + cadre + W) / 2, 0.04f, L - 0.006f), new Vector3(W - px1 - cadre, 0.08f, 0.012f), mPlinthe);

        // Radiateur et trappe de visite (mur Ouest)
        var radiateur = Child(equip, "Radiateur");
        for (int i = 0; i < 16; i++)
            Box("Element_" + i, radiateur, new Vector3(0.12f, 0.5f, 1.9f + i * 0.065f), new Vector3(0.1f, 0.6f, 0.045f), mPVC);
        var trappe = Child(equip, "Trappe_Visite");
        Box("Cadre", trappe, new Vector3(0.008f, 2.12f, 3.6f), new Vector3(0.016f, 0.62f, 0.78f), mPVC);
        Box("Panneau", trappe, new Vector3(0.012f, 2.12f, 3.6f), new Vector3(0.016f, 0.56f, 0.72f), mMurCrepi);

        // Petit tableau blanc (mur Est, côté Sud)
        Box("Tableau_Est", equip, new Vector3(W - 0.015f, 1.65f, 1.3f), new Vector3(0.02f, 1.2f, 1.6f), mTableau);

        // ---------- Plafond : dalles LED + bouche de soufflage ----------
        float[] lx = { 1.5f, 3.3f };
        float[] lz = { 1.5f, 3.3f, 5.1f };
        int n = 0;
        foreach (var x in lx)
            foreach (var z in lz)
            {
                var p = Child(eclairage, "Dalle_LED_" + (++n));
                p.position = new Vector3(x, H, z);
                Box("Diffuseur", p, new Vector3(x, H - 0.006f, z), new Vector3(0.58f, 0.012f, 0.58f), mLedPanel);
                var lgo = new GameObject("Lumiere");
                lgo.transform.SetParent(p, false);
                lgo.transform.position = new Vector3(x, H - 0.25f, z);
                var li = lgo.AddComponent<Light>();
                li.type = LightType.Point;
                li.range = 5.5f;
                li.intensity = isHDRP ? 600f : 0.9f;
                li.color = new Color(1f, 0.97f, 0.92f);
                li.shadows = LightShadows.Soft;
                li.shadowStrength = 0.6f;
            }
        var bouche = Child(equip, "Bouche_Soufflage");
        var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = "Diffuseur_Rond";
        cyl.transform.SetParent(bouche, false);
        cyl.transform.position = new Vector3(2.15f, H - 0.02f, L - 0.6f);
        cyl.transform.localScale = new Vector3(0.45f, 0.02f, 0.45f);
        cyl.GetComponent<Renderer>().sharedMaterial = mPVC;

        // ---------- Mobilier (tables blanches à pieds bordeaux) ----------
        Table("Table_Est_1", mobilier, new Vector3(W - 0.4f, 0, 3.4f), new Vector2(0.8f, 1.6f), mPlateau, mPiedTable);
        Table("Table_Est_2", mobilier, new Vector3(W - 0.4f, 0, 5.0f), new Vector2(0.8f, 1.6f), mPlateau, mPiedTable);
        Table("Table_Ouest_1", mobilier, new Vector3(0.4f, 0, 3.4f), new Vector2(0.8f, 1.6f), mPlateau, mPiedTable);
        Table("Table_Ouest_2", mobilier, new Vector3(0.4f, 0, 5.0f), new Vector2(0.8f, 1.6f), mPlateau, mPiedTable);

        // ---------- Ambiance, sonde de réflexion, caméra ----------
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.55f, 0.56f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.44f);
        RenderSettings.ambientGroundColor = new Color(0.35f, 0.32f, 0.25f);
        RenderSettings.skybox = null;

        var probeGo = new GameObject("Sonde_Reflexion");
        probeGo.transform.SetParent(eclairage, false);
        probeGo.transform.position = new Vector3(W / 2, 1.3f, L / 2);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.size = new Vector3(W, H, L);
        probe.boxProjection = true;
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;

        var camGo = new GameObject("Camera_Visite");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(W / 2, 1.6f, 0.5f);
        camGo.transform.rotation = Quaternion.Euler(5f, 0f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.nearClipPlane = 0.05f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<FablabFlyCamera>();

        Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        FablabWebGLBuild.EnregistrerScenes();
        Selection.activeGameObject = salle.gameObject;
        SceneView.lastActiveSceneView?.FrameSelected();
        Debug.Log("[FABLAB] Salle construite : " + ScenePath + " (" + (isURP ? "URP" : isHDRP ? "HDRP" : "Built-in") + ")");
    }

    // ================= Aides =================
    public static void DetectPipeline()
    {
        var rp = GraphicsSettings.currentRenderPipeline;
        string t = rp != null ? rp.GetType().Name : "";
        isURP = t.Contains("Universal");
        isHDRP = t.Contains("HDRenderPipeline");
        litShader = Shader.Find(isURP ? "Universal Render Pipeline/Lit" : isHDRP ? "HDRP/Lit" : "Standard");
        if (litShader == null) litShader = Shader.Find("Standard");
    }

    public static void PrepareTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { TexDir }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) continue;
            bool normal = path.Contains("_Normal");
            bool changed = false;
            if (normal && imp.textureType != TextureImporterType.NormalMap) { imp.textureType = TextureImporterType.NormalMap; changed = true; }
            if (imp.wrapMode != TextureWrapMode.Repeat && !path.Contains("Affiche")) { imp.wrapMode = TextureWrapMode.Repeat; changed = true; }
            if (imp.anisoLevel < 8) { imp.anisoLevel = 8; changed = true; }
            if (changed) imp.SaveAndReimport();
        }
    }

    static Texture2D Tex(string name) =>
        name == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(TexDir + "/" + name + ".jpg");

    // tileMeters : taille réelle (m) couverte par une répétition de la texture (0 = étirée sur l'objet)
    public static Material Mat(string name, Color col, string albedo, string normal, float tileMeters, float smooth, float normalScale = 1f, float metal = 0f)
    {
        string path = MatDir + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(litShader); AssetDatabase.CreateAsset(m, path); }
        m.shader = litShader;
        var a = Tex(albedo);
        var nm = Tex(normal);
        Vector2 tiling = tileMeters > 0 ? Vector2.one / tileMeters : Vector2.one;
        foreach (var p in new[] { "_BaseColor", "_Color" }) if (m.HasProperty(p)) m.SetColor(p, col);
        foreach (var p in new[] { "_BaseMap", "_MainTex", "_BaseColorMap" })
            if (m.HasProperty(p)) { m.SetTexture(p, a); m.SetTextureScale(p, tiling); }
        foreach (var p in new[] { "_BumpMap", "_NormalMap" })
            if (m.HasProperty(p)) { m.SetTexture(p, nm); m.SetTextureScale(p, tiling); }
        if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", normalScale);
        if (m.HasProperty("_NormalScale")) m.SetFloat("_NormalScale", normalScale);
        if (nm != null) { m.EnableKeyword("_NORMALMAP"); m.EnableKeyword("_NORMALMAP_TANGENT_SPACE"); }
        foreach (var p in new[] { "_Smoothness", "_Glossiness" }) if (m.HasProperty(p)) m.SetFloat(p, smooth);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
        EditorUtility.SetDirty(m);
        return m;
    }

    public static void SetEmission(Material m, Color c)
    {
        m.EnableKeyword("_EMISSION");
        m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        foreach (var p in new[] { "_EmissionColor", "_EmissiveColor" }) if (m.HasProperty(p)) m.SetColor(p, c);
        EditorUtility.SetDirty(m);
    }

    public static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    public static void Table(string name, Transform parent, Vector3 center, Vector2 sizeXZ, Material top, Material legs)
    {
        var t = Child(parent, name);
        t.position = center;
        float h = 0.75f;
        Box("Plateau", t, center + new Vector3(0, h - 0.015f, 0), new Vector3(sizeXZ.x, 0.03f, sizeXZ.y), top);
        float dx = sizeXZ.x / 2 - 0.03f, dz = sizeXZ.y / 2 - 0.03f;
        foreach (var sx in new[] { -1, 1 })
            foreach (var sz in new[] { -1, 1 })
                Box("Pied", t, center + new Vector3(sx * dx, (h - 0.03f) / 2, sz * dz), new Vector3(0.035f, h - 0.03f, 0.035f), legs);
        Box("Ceinture", t, center + new Vector3(0, h - 0.06f, 0), new Vector3(sizeXZ.x - 0.06f, 0.04f, sizeXZ.y - 0.06f), legs);
    }

    public static GameObject Quad(string name, Transform parent, Vector3 center, Vector2 size, Vector3 facing, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.transform.rotation = Quaternion.LookRotation(-facing);
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    // Boîte dont les UV sont exprimées en mètres (monde) : les textures gardent la même échelle partout.
    public static GameObject Box(string name, Transform parent, Vector3 center, Vector3 size, Material m)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = center;
        go.isStatic = true;
        var mesh = BoxMesh(size, center);
        mesh.name = name;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    public static Mesh BoxMesh(Vector3 s, Vector3 c)
    {
        Vector3 h = s / 2;
        var v = new System.Collections.Generic.List<Vector3>();
        var nrm = new System.Collections.Generic.List<Vector3>();
        var uv = new System.Collections.Generic.List<Vector2>();
        var tri = new System.Collections.Generic.List<int>();
        void Face(Vector3 n, Vector3 u, Vector3 w)
        {
            // n: normale, u/w: axes de la face (demi-tailles incluses)
            int i = v.Count;
            Vector3 o = Vector3.Scale(n, h);
            Vector3[] p = { o - u - w, o + u - w, o + u + w, o - u + w };
            foreach (var q in p)
            {
                v.Add(q);
                nrm.Add(n);
                Vector3 wp = q + c; // position monde -> UV en mètres
                Vector3 un = u.normalized, wn = w.normalized;
                uv.Add(new Vector2(Vector3.Dot(wp, un), Vector3.Dot(wp, wn)));
            }
            // Unity : face visible si cross(p1-p0, p2-p0) pointe vers la normale
            if (Vector3.Dot(Vector3.Cross(w, u), n) > 0)
                tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            else
                tri.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }
        Face(Vector3.right, new Vector3(0, 0, -h.z), new Vector3(0, h.y, 0));
        Face(Vector3.left, new Vector3(0, 0, h.z), new Vector3(0, h.y, 0));
        Face(Vector3.up, new Vector3(h.x, 0, 0), new Vector3(0, 0, -h.z));
        Face(Vector3.down, new Vector3(h.x, 0, 0), new Vector3(0, 0, h.z));
        Face(Vector3.forward, new Vector3(h.x, 0, 0), new Vector3(0, h.y, 0));
        Face(Vector3.back, new Vector3(-h.x, 0, 0), new Vector3(0, h.y, 0));
        var mesh = new Mesh();
        mesh.SetVertices(v);
        mesh.SetNormals(nrm);
        mesh.SetUVs(0, uv);
        mesh.SetTriangles(tri, 0);
        mesh.RecalculateTangents();
        mesh.RecalculateBounds();
        return mesh;
    }
}
