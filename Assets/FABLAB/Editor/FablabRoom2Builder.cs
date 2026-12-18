// Salle 2 du FABLAB (4,5 m x 10 m) : salle des imprimantes 3D et de la CNC Roland MDX-50.
// Menu : FABLAB > Construire la salle 2  -> Assets/FABLAB/Scenes/Salle2_FABLAB.unity
// Repère : X = largeur 0 -> 4,5 (mur Ouest -> mur Est), Z = longueur 0 -> 10 (mur Sud -> mur Nord), Y = hauteur.
// Mur Sud = porte d'entrée ; mur Ouest = paillasse des imprimantes + vitrage sur l'atelier ;
// mur Nord = fenêtres sur jardin, hotte et CNC ; mur Est = paillasse électronique + vitrage, porte vitrée vers la salle laser.
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using B = FablabRoomBuilder;

public static class FablabRoom2Builder
{
    const float W = 4.5f;      // largeur (X)
    const float L = 10.0f;     // longueur (Z)
    const float H = 3.00f;     // hauteur sous plafond estimée (à confirmer)
    const float E = 0.2f;      // épaisseur des murs
    const string ScenePath = "Assets/FABLAB/Scenes/Salle2_FABLAB.unity";

    const float BancH = 0.90f; // hauteur des paillasses
    const float BancP = 0.75f; // profondeur des paillasses

    [MenuItem("FABLAB/Construire la salle 2")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        B.DetectPipeline();
        B.PrepareTextures();
        QualitySettings.pixelLightCount = Mathf.Max(QualitySettings.pixelLightCount, 8);

        // ---------- Matériaux ----------
        var mCrepi = B.Mat("Mur_Crepi", new Color(0.97f, 0.97f, 0.96f), "Mur_Crepi_Albedo", "Mur_Crepi_Normal", 0.6f, 0.15f, 0.8f);
        var mBlanc = B.Mat("Mur_Blanc_Provisoire", new Color(0.95f, 0.95f, 0.95f), null, null, 1f, 0.1f);
        var mSol = B.Mat("Sol_Carrelage", Color.white, "Sol_Carrelage_Albedo", "Sol_Carrelage_Normal", 0.6f, 0.35f, 0.6f);
        var mPlafond = B.Mat("Plafond_Peint", new Color(0.93f, 0.93f, 0.92f), "Mur_Crepi_Albedo", "Mur_Crepi_Normal", 1.2f, 0.05f, 0.3f);
        var mPlinthe = B.Mat("Plinthe_Gres", new Color(0.55f, 0.53f, 0.5f), null, null, 1f, 0.3f);
        var mPVC = B.Mat("PVC_Blanc", new Color(0.93f, 0.93f, 0.92f), null, null, 1f, 0.5f);
        var mPorte = B.Mat("Porte_Grise", new Color(0.72f, 0.73f, 0.74f), null, null, 1f, 0.35f);
        var mMetal = B.Mat("Metal_Chrome", new Color(0.8f, 0.8f, 0.8f), null, null, 1f, 0.85f, 1f, 1f);
        var mGalva = B.Mat("Metal_Galvanise", new Color(0.7f, 0.71f, 0.72f), null, null, 1f, 0.55f, 1f, 0.9f);
        var mNoir = B.Mat("Plastique_Noir", new Color(0.05f, 0.05f, 0.05f), null, null, 1f, 0.4f);
        var mPlateau = B.Mat("Plateau_Table", new Color(0.92f, 0.92f, 0.9f), null, null, 1f, 0.4f);
        var mPiedBlanc = B.Mat("Pied_Table_Blanc", new Color(0.9f, 0.9f, 0.9f), null, null, 1f, 0.5f, 1f, 0.3f);
        var mPiedRouge = B.Mat("Pied_Table_Rouge", new Color(0.55f, 0.06f, 0.08f), null, null, 1f, 0.5f, 1f, 0.5f);
        var mBleu = B.Mat("Plastique_Bleu", new Color(0.15f, 0.35f, 0.8f), null, null, 1f, 0.5f);
        var mRouge = B.Mat("Plastique_Rouge", new Color(0.85f, 0.15f, 0.12f), null, null, 1f, 0.5f);
        var mVert = B.Mat("Plastique_Vert", new Color(0.35f, 0.85f, 0.2f), null, null, 1f, 0.5f);
        var mGrisFonce = B.Mat("Plastique_Gris_Fonce", new Color(0.22f, 0.23f, 0.25f), null, null, 1f, 0.45f);
        var mGrisClair = B.Mat("Plastique_Gris_Clair", new Color(0.78f, 0.79f, 0.8f), null, null, 1f, 0.45f);
        var mVitreFumee = B.Mat("Vitre_Fumee", new Color(0.04f, 0.04f, 0.05f), null, null, 1f, 0.95f);
        var mAcrylique = Transparent(B.Mat("Acrylique_Transparent", new Color(0.85f, 0.95f, 1f, 0.18f), null, null, 1f, 0.95f));
        var mVerre = Transparent(B.Mat("Verre_Fenetre", new Color(0.8f, 0.9f, 0.95f, 0.12f), null, null, 1f, 0.98f));
        var mLumInterne = B.Mat("Eclairage_Interne_Machine", new Color(0.8f, 0.9f, 1f), null, null, 1f, 0.3f);
        B.SetEmission(mLumInterne, new Color(0.7f, 0.85f, 1f) * 1.5f);
        var mTube = B.Mat("Tube_Fluo", Color.white, null, null, 1f, 0.3f);
        B.SetEmission(mTube, new Color(1f, 0.98f, 0.94f) * 3f);
        var mVueAtelier = Backdrop("Vue_Atelier", 1.0f);
        var mVueJardin = Backdrop("Vue_Jardin", 1.3f);
        var mVueLaser = B.Mat("Vue_Salle_Laser", new Color(0.85f, 0.86f, 0.86f), null, null, 1f, 0.2f);
        B.SetEmission(mVueLaser, new Color(0.6f, 0.6f, 0.6f));
        var mConsignes = B.Mat("Affiche_Consignes", Color.white, "Porte2_Consignes", null, 0f, 0.2f);
        var mAffiche = B.Mat("Affiche_FabLab", Color.white, "Affiche_FabLab", null, 0f, 0.25f);
        var mExtincteur = B.Mat("Panneau_Extincteur", Color.white, "Panneau_Extincteur", null, 0f, 0.3f);
        var mFacadeCNC = B.Mat("CNC_MDX50_Facade", Color.white, "CNC_MDX50_Facade", null, 0f, 0.6f);
        var mVueEst = Backdrop("Vue_Est", 1.0f);
        var mBois = B.Mat("Bois_Tabouret", new Color(0.62f, 0.45f, 0.28f), null, null, 1f, 0.35f);
        var mVoyant = B.Mat("Voyant_Etat", Color.white, null, null, 1f, 0.6f);
        B.SetEmission(mVoyant, Color.white);

        // ---------- Scène ----------
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var salle = new GameObject("FABLAB_Salle2").transform;
        var structure = B.Child(salle, "Structure");
        var murs = B.Child(structure, "Murs");
        var equip = B.Child(salle, "Equipements_Fixes");
        var eclairage = B.Child(salle, "Eclairage");
        var mobilier = B.Child(salle, "Mobilier");
        var machines = B.Child(salle, "Machines");

        B.Box("Sol", structure, new Vector3(W / 2, -0.05f, L / 2), new Vector3(W + 2 * E, 0.1f, L + 2 * E), mSol);
        B.Box("Plafond", structure, new Vector3(W / 2, H + 0.05f, L / 2), new Vector3(W + 2 * E, 0.1f, L + 2 * E), mPlafond);

        // ---- Mur Sud : porte d'entrée (vantail 0,90 + semi-fixe 0,30) ----
        float dx0 = 0.95f, dw = 1.25f, dh = 2.10f, dx1 = dx0 + dw;
        var sud = B.Child(murs, "Mur_Sud");
        B.Box("Sud_Gauche", sud, new Vector3(dx0 / 2, H / 2, -E / 2), new Vector3(dx0, H, E), mCrepi);
        B.Box("Sud_Imposte", sud, new Vector3(dx0 + dw / 2, (dh + H) / 2, -E / 2), new Vector3(dw, H - dh, E), mCrepi);
        B.Box("Sud_Droite", sud, new Vector3((dx1 + W) / 2, H / 2, -E / 2), new Vector3(W - dx1, H, E), mCrepi);
        var porte = B.Child(equip, "Porte_Entree");
        B.Box("Cadre_G", porte, new Vector3(dx0 - 0.03f, dh / 2, 0.01f), new Vector3(0.06f, dh + 0.06f, 0.05f), mPorte);
        B.Box("Cadre_D", porte, new Vector3(dx1 + 0.03f, dh / 2, 0.01f), new Vector3(0.06f, dh + 0.06f, 0.05f), mPorte);
        B.Box("Cadre_Haut", porte, new Vector3(dx0 + dw / 2, dh + 0.03f, 0.01f), new Vector3(dw + 0.12f, 0.06f, 0.05f), mPorte);
        B.Box("Semi_Fixe", porte, new Vector3(dx0 + 0.15f, dh / 2, -0.04f), new Vector3(0.30f, dh, 0.045f), mPorte);
        B.Box("Vantail", porte, new Vector3(dx0 + 0.30f + 0.475f, dh / 2, -0.04f), new Vector3(0.94f, dh, 0.045f), mPorte);
        B.Box("Joint_Vantaux", porte, new Vector3(dx0 + 0.30f, dh / 2, -0.012f), new Vector3(0.02f, dh, 0.01f), mGrisClair);
        B.Box("Bequille", porte, new Vector3(dx0 + 0.42f, 1.05f, -0.005f), new Vector3(0.12f, 0.08f, 0.02f), mMetal);
        B.Quad("Consignes", porte, new Vector3(dx0 + 0.85f, 1.55f, -0.012f), new Vector2(0.21f, 0.30f), Vector3.forward, mConsignes);
        B.Box("Coffret_Mural", equip, new Vector3(dx0 + 0.55f, 2.55f, 0.15f), new Vector3(0.45f, 0.4f, 0.3f), mGrisClair);
        B.Quad("Affiche_FabLab", equip, new Vector3(dx1 + 0.85f, 1.70f, 0.006f), new Vector2(1.10f, 1.35f), Vector3.forward, mAffiche);
        B.Quad("Panneau_Extincteur", equip, new Vector3(dx1 + 0.90f, 0.88f, 0.006f), new Vector2(0.15f, 0.22f), Vector3.forward, mExtincteur);
        B.Box("Thermostat", equip, new Vector3(dx1 + 0.17f, 1.30f, 0.03f), new Vector3(0.14f, 0.12f, 0.05f), mGrisClair);

        // ---- Mur Ouest : vitrage intérieur sur l'atelier ----
        float vz0 = 2.30f, vz1 = 5.80f, vy0 = 1.15f, vy1 = 2.55f;
        var ouest = B.Child(murs, "Mur_Ouest");
        B.Box("Ouest_Sud", ouest, new Vector3(-E / 2, H / 2, vz0 / 2 - E / 2), new Vector3(E, H, vz0 + E), mCrepi);
        B.Box("Ouest_Nord", ouest, new Vector3(-E / 2, H / 2, (vz1 + L + E) / 2), new Vector3(E, H, L + E - vz1), mCrepi);
        B.Box("Ouest_Allege", ouest, new Vector3(-E / 2, vy0 / 2, (vz0 + vz1) / 2), new Vector3(E, vy0, vz1 - vz0), mCrepi);
        B.Box("Ouest_Linteau", ouest, new Vector3(-E / 2, (vy1 + H) / 2, (vz0 + vz1) / 2), new Vector3(E, H - vy1, vz1 - vz0), mCrepi);
        Fenetre("Vitrage_Atelier", equip, new Vector3(-E / 2, (vy0 + vy1) / 2, (vz0 + vz1) / 2), new Vector2(vz1 - vz0, vy1 - vy0), Vector3.right, mPVC, mVerre);
        B.Quad("Vue_Atelier", equip, new Vector3(-1.2f, (vy0 + vy1) / 2 + 0.1f, (vz0 + vz1) / 2), new Vector2(4.6f, 2.3f), Vector3.right, mVueAtelier);

        // ---- Mur Nord : 3 fenêtres sur jardin ----
        float fy0 = 1.75f, fy1 = 2.80f;
        float[] fx0 = { 0.30f, 1.70f, 3.10f };
        const float fw = 1.15f;
        var nord = B.Child(murs, "Mur_Nord");
        B.Box("Nord_Allege", nord, new Vector3(W / 2, fy0 / 2, L + E / 2), new Vector3(W, fy0, E), mCrepi);
        B.Box("Nord_Linteau", nord, new Vector3(W / 2, (fy1 + H) / 2, L + E / 2), new Vector3(W, H - fy1, E), mCrepi);
        float prev = 0f;
        for (int i = 0; i <= fx0.Length; i++)
        {
            float next = i < fx0.Length ? fx0[i] : W;
            if (next - prev > 0.001f)
                B.Box("Nord_Trumeau_" + i, nord, new Vector3((prev + next) / 2, (fy0 + fy1) / 2, L + E / 2), new Vector3(next - prev, fy1 - fy0, E), mCrepi);
            if (i < fx0.Length)
            {
                Fenetre("Fenetre_Jardin_" + (i + 1), equip, new Vector3(fx0[i] + fw / 2, (fy0 + fy1) / 2, L + E / 2), new Vector2(fw, fy1 - fy0), Vector3.back, mPVC, mVerre);
                prev = fx0[i] + fw;
            }
        }
        B.Quad("Vue_Jardin", equip, new Vector3(W / 2, (fy0 + fy1) / 2 + 0.2f, L + 1.5f), new Vector2(6.5f, 2.4f), Vector3.back, mVueJardin);

        // ---- Mur Est : porte vitrée vers la salle laser (côté Nord), reste provisoire ----
        float gz0 = 8.10f, gz1 = 9.40f, gh = 2.20f;
        var est = B.Child(murs, "Mur_Est");
        float ez0 = 3.40f, ez1 = 7.95f; // vitrage intérieur au-dessus de la paillasse Est
        B.Box("Est_Sud", est, new Vector3(W + E / 2, H / 2, ez0 / 2 - E / 2), new Vector3(E, H, ez0 + E), mCrepi);
        B.Box("Est_Entre_Vitrage_Porte", est, new Vector3(W + E / 2, H / 2, (ez1 + gz0) / 2), new Vector3(E, H, gz0 - ez1), mCrepi);
        B.Box("Est_Allege", est, new Vector3(W + E / 2, vy0 / 2, (ez0 + ez1) / 2), new Vector3(E, vy0, ez1 - ez0), mCrepi);
        B.Box("Est_Linteau", est, new Vector3(W + E / 2, (vy1 + H) / 2, (ez0 + ez1) / 2), new Vector3(E, H - vy1, ez1 - ez0), mCrepi);
        Fenetre("Vitrage_Est", equip, new Vector3(W + E / 2, (vy0 + vy1) / 2, (ez0 + ez1) / 2), new Vector2(ez1 - ez0, vy1 - vy0), Vector3.left, mPVC, mVerre);
        B.Box("Montant_Vitrage_Est", equip, new Vector3(W + E / 2, (vy0 + vy1) / 2, (ez0 + ez1) / 2), new Vector3(E + 0.02f, vy1 - vy0, 0.06f), mPVC);
        B.Quad("Vue_Est", equip, new Vector3(W + 1.2f, (vy0 + vy1) / 2 + 0.1f, (ez0 + ez1) / 2), new Vector2(5.5f, 2.2f), Vector3.left, mVueEst);
        // Retour de mur au bout Sud de la paillasse Est, avec tablette
        B.Box("Retour_Mur_Est", est, new Vector3(W - 0.45f, H / 2, 2.85f), new Vector3(0.9f, H, 0.2f), mCrepi);
        B.Box("Tablette_Vitrage_Est", equip, new Vector3(W - 0.08f, vy0 - 0.01f, (2.95f + ez1) / 2), new Vector3(0.16f, 0.025f, ez1 - 2.95f), mPVC);
        B.Box("Est_Nord", est, new Vector3(W + E / 2, H / 2, (gz1 + L + E) / 2), new Vector3(E, H, L + E - gz1), mCrepi);
        B.Box("Est_Imposte", est, new Vector3(W + E / 2, (gh + H) / 2, (gz0 + gz1) / 2), new Vector3(E, H - gh, gz1 - gz0), mCrepi);
        var pv = B.Child(equip, "Porte_Vitree_Laser");
        B.Box("Montant_1", pv, new Vector3(W - 0.02f, gh / 2, gz0 + 0.03f), new Vector3(0.05f, gh, 0.06f), mGrisClair);
        B.Box("Montant_2", pv, new Vector3(W - 0.02f, gh / 2, gz1 - 0.03f), new Vector3(0.05f, gh, 0.06f), mGrisClair);
        B.Box("Traverse", pv, new Vector3(W - 0.02f, gh - 0.03f, (gz0 + gz1) / 2), new Vector3(0.05f, 0.06f, gz1 - gz0), mGrisClair);
        B.Box("Vitre", pv, new Vector3(W + 0.02f, gh / 2, (gz0 + gz1) / 2), new Vector3(0.01f, gh - 0.06f, gz1 - gz0 - 0.12f), mVerre);
        B.Quad("Fond_Salle_Laser", pv, new Vector3(W + 2.0f, 1.4f, (gz0 + gz1) / 2), new Vector2(3f, 2.8f), Vector3.left, mVueLaser);
        B.Box("Sol_Salle_Laser", pv, new Vector3(W + 1.0f, -0.05f, (gz0 + gz1) / 2), new Vector3(2f, 0.1f, 2f), mSol);

        // ---- Poteau, radiateurs, plinthes, câbles, trousse de secours ----
        B.Box("Poteau_NO", equip, new Vector3(0.18f, H / 2, 9.15f), new Vector3(0.36f, H, 0.36f), mCrepi);
        var rad = B.Child(equip, "Radiateur_Fonte");
        for (int i = 0; i < 14; i++)
            B.Box("Element_" + i, rad, new Vector3(0.55f + i * 0.065f, 0.55f, L - 0.12f), new Vector3(0.045f, 0.75f, 0.14f), mPVC);
        B.Box("Plinthe_Ouest", equip, new Vector3(0.005f, 0.05f, L / 2), new Vector3(0.01f, 0.1f, L), mPlinthe);
        B.Box("Plinthe_Nord", equip, new Vector3(W / 2, 0.05f, L - 0.005f), new Vector3(W, 0.1f, 0.01f), mPlinthe);
        B.Box("Plinthe_Sud", equip, new Vector3((dx1 + 0.06f + W) / 2, 0.05f, 0.005f), new Vector3(W - dx1 - 0.06f, 0.1f, 0.01f), mPlinthe);
        B.Box("Goulotte_Nord", equip, new Vector3(W / 2, 1.30f, L - 0.03f), new Vector3(W, 0.12f, 0.06f), mPVC);
        var cables = B.Child(equip, "Ratelier_Cordons");
        B.Box("Barre", cables, new Vector3(1.05f, 1.62f, L - 0.04f), new Vector3(0.9f, 0.02f, 0.03f), mMetal);
        var rnd = new System.Random(3);
        Material[] cc = { mRouge, mVert, mNoir, mBleu };
        for (int i = 0; i < 40; i++)
        {
            float len = 0.2f + (float)rnd.NextDouble() * 0.35f;
            B.Box("Cordon_" + i, cables, new Vector3(0.62f + i * 0.022f, 1.61f - len / 2, L - 0.05f), new Vector3(0.006f, len, 0.006f), cc[rnd.Next(cc.Length)]);
        }
        var trousse = B.Child(equip, "Trousse_Secours");
        B.Box("Boite", trousse, new Vector3(1.75f, 1.52f, L - 0.07f), new Vector3(0.36f, 0.26f, 0.12f), mRouge);
        B.Box("Croix_H", trousse, new Vector3(1.75f, 1.52f, L - 0.135f), new Vector3(0.09f, 0.03f, 0.01f), mPVC);
        B.Box("Croix_V", trousse, new Vector3(1.75f, 1.52f, L - 0.135f), new Vector3(0.03f, 0.09f, 0.01f), mPVC);

        // ---- Hotte au-dessus de la CNC ----
        var hotte = B.Child(equip, "Hotte_Aspiration");
        B.Box("Caisson", hotte, new Vector3(2.35f, 2.55f, L - 0.45f), new Vector3(1.7f, 0.35f, 0.9f), mGalva);
        B.Box("Gaine", hotte, new Vector3(2.35f, (2.72f + H) / 2, L - 0.45f), new Vector3(0.3f, H - 2.72f, 0.3f), mGalva);

        // ---- Réseaux au plafond ----
        var reseaux = B.Child(equip, "Reseaux_Plafond");
        Tuyau("Tuyau_Noir_1", reseaux, new Vector3(1.0f, H - 0.15f, L / 2), 0.07f, L, Vector3.forward, mNoir);
        Tuyau("Tuyau_Noir_2", reseaux, new Vector3(1.3f, H - 0.15f, L / 2), 0.07f, L, Vector3.forward, mNoir);
        Tuyau("Gaine_Ventilation", reseaux, new Vector3(3.9f, H - 0.25f, 8.0f), 0.25f, 4.0f, Vector3.forward, mGalva);

        // ---- Éclairage : réglettes fluo ----
        float[] lx = { 1.3f, 3.2f };
        float[] lz = { 1.4f, 3.8f, 6.2f, 8.6f };
        int n = 0;
        foreach (var x in lx)
            foreach (var z in lz)
            {
                var r = B.Child(eclairage, "Reglette_" + (++n));
                B.Box("Boitier", r, new Vector3(x, H - 0.04f, z), new Vector3(0.12f, 0.06f, 1.5f), mPVC);
                B.Box("Tube", r, new Vector3(x, H - 0.075f, z), new Vector3(0.06f, 0.015f, 1.45f), mTube);
                var lgo = new GameObject("Lumiere");
                lgo.transform.SetParent(r, false);
                lgo.transform.position = new Vector3(x, H - 0.3f, z);
                var li = lgo.AddComponent<Light>();
                li.type = LightType.Point;
                li.range = 6f;
                li.intensity = B.isHDRP ? 800f : 0.85f;
                li.color = new Color(1f, 0.97f, 0.93f);
                li.shadows = LightShadows.Soft;
                li.shadowStrength = 0.55f;
            }
        // Lumière du jour par les fenêtres
        var jour = new GameObject("Lumiere_Jour");
        jour.transform.SetParent(eclairage, false);
        jour.transform.position = new Vector3(W / 2, 2.3f, L - 0.6f);
        jour.transform.rotation = Quaternion.Euler(25f, 180f, 0f);
        var lj = jour.AddComponent<Light>();
        lj.type = LightType.Spot;
        lj.spotAngle = 120f;
        lj.range = 9f;
        lj.intensity = B.isHDRP ? 1500f : 0.9f;
        lj.color = new Color(0.9f, 0.95f, 1f);
        lj.shadows = LightShadows.Soft;

        // ---------- Mobilier ----------
        // Paillasse Ouest (imprimantes) : de z = 0,35 à 6,90
        Paillasse("Paillasse_Ouest", mobilier, new Vector3(BancP / 2, 0, 3.46f), new Vector2(BancP, 6.88f), true, mPlateau, mPiedBlanc);
        // Petit meuble d'angle posé sur la paillasse, contre le mur Sud (flacons, gants...)
        var meuble = B.Child(mobilier, "Meuble_Angle");
        float yb0 = BancH, hm = 0.24f, pm = 0.30f;
        B.Box("Dessus", meuble, new Vector3(pm / 2, yb0 + hm, 0.30f), new Vector3(pm, 0.025f, 0.56f), mPVC);
        B.Box("Joue_Sud", meuble, new Vector3(pm / 2, yb0 + hm / 2, 0.03f), new Vector3(pm, hm, 0.02f), mPVC);
        B.Box("Joue_Nord", meuble, new Vector3(pm / 2, yb0 + hm / 2, 0.57f), new Vector3(pm, hm, 0.02f), mPVC);
        B.Box("Fond", meuble, new Vector3(0.01f, yb0 + hm / 2, 0.30f), new Vector3(0.02f, hm, 0.56f), mPVC);
        float[] caissons = { 1.05f, 1.55f, 2.95f, 3.45f, 4.55f, 5.05f, 6.20f };
        for (int i = 0; i < caissons.Length; i++)
            Caisson("Caisson_Tiroirs_" + (i + 1), mobilier, new Vector3(0.32f, 0, caissons[i]), mPVC, mBleu, mNoir);

        // Paillasse Est (électronique, poste informatique) : de z = 2,95 à 7,90
        Paillasse("Paillasse_Est", mobilier, new Vector3(W - BancP / 2, 0, 5.425f), new Vector2(BancP, 4.95f), true, mPlateau, mPiedBlanc);
        float[] caissonsEst = { 3.45f, 4.55f, 5.10f, 6.30f };
        for (int i = 0; i < caissonsEst.Length; i++)
            Caisson("Caisson_Est_" + (i + 1), mobilier, new Vector3(W - 0.32f, 0, caissonsEst[i]), mPVC, mRouge, mNoir, -1f);
        foreach (var z in new[] { 6.0f, 7.0f })
            Tabouret("Tabouret", mobilier, new Vector3(W - 1.05f, 0, z), mBois, mGrisFonce);
        var deco = B.Child(mobilier, "Poste_Electronique");
        float yb = BancH, xm = W - 0.55f; // fond de paillasse (côté mur)
        float xc = W - 0.38f; // casiers contre le vitrage
        B.Box("Casier_Bleu_1", deco, new Vector3(xc, yb + 0.22f, 6.95f), new Vector3(0.16f, 0.44f, 0.30f), mBleu);
        B.Box("Casier_Bleu_2", deco, new Vector3(xc, yb + 0.22f, 4.65f), new Vector3(0.16f, 0.44f, 0.30f), mBleu);
        B.Box("Casier_Rouge_2", deco, new Vector3(xc, yb + 0.22f, 4.30f), new Vector3(0.16f, 0.44f, 0.30f), mRouge);
        B.Box("Oscilloscope", deco, new Vector3(xc, yb + 0.54f, 4.30f), new Vector3(0.22f, 0.18f, 0.30f), mGrisClair);
        // Alimentations de labo et bobine du projet électronique
        B.Box("Alimentation_1", deco, new Vector3(xm, yb + 0.07f, 7.35f), new Vector3(0.30f, 0.14f, 0.26f), mGrisClair);
        B.Box("Alimentation_2", deco, new Vector3(xm, yb + 0.21f, 7.35f), new Vector3(0.30f, 0.14f, 0.26f), mGrisClair);
        Tuyau("Bobine_Haut", deco, new Vector3(W - 0.45f, yb + 0.30f, 7.72f), 0.40f, 0.05f, Vector3.up, mBleu);
        Tuyau("Bobine_Bas", deco, new Vector3(W - 0.45f, yb + 0.05f, 7.72f), 0.40f, 0.05f, Vector3.up, mBleu);
        Tuyau("Bobine_Cadre", deco, new Vector3(W - 0.45f, yb + 0.18f, 7.72f), 0.34f, 0.22f, Vector3.up, mVert);
        // Poste informatique (2 écrans + UC)
        foreach (var z in new[] { 6.25f, 5.75f })
        {
            B.Box("Ecran", deco, new Vector3(W - 0.40f, yb + 0.30f, z), new Vector3(0.03f, 0.34f, 0.48f), mNoir);
            B.Box("Pied_Ecran", deco, new Vector3(W - 0.37f, yb + 0.07f, z), new Vector3(0.12f, 0.14f, 0.05f), mGrisFonce);
        }
        B.Box("Clavier", deco, new Vector3(W - 0.62f, yb + 0.01f, 6.0f), new Vector3(0.15f, 0.02f, 0.45f), mNoir);
        B.Box("UC", deco, new Vector3(W - 0.40f, yb + 0.20f, 6.62f), new Vector3(0.30f, 0.40f, 0.18f), mNoir);
        // Tour à bobines de filament posée sur la Volumic
        Tuyau("Tour_Filament", deco, new Vector3(W - 0.40f, yb + 0.92f, 5.15f), 0.30f, 0.45f, Vector3.up, B.Mat("Plastique_Orange", new Color(0.95f, 0.45f, 0.1f), null, null, 1f, 0.45f));
        // Stations de soudure en bord de paillasse
        B.Box("Station_Soudure_1", deco, new Vector3(W - 0.58f, yb + 0.05f, 4.65f), new Vector3(0.15f, 0.10f, 0.18f), mBleu);
        B.Box("Station_Soudure_2", deco, new Vector3(W - 0.58f, yb + 0.06f, 4.30f), new Vector3(0.18f, 0.12f, 0.20f), mNoir);
        // Table CNC le long du mur Nord (pieds rouges)
        Paillasse("Table_CNC", mobilier, new Vector3((1.55f + W) / 2, 0, L - BancP / 2), new Vector2(W - 1.55f, BancP), false, mPlateau, mPiedRouge, 0.80f);
        // Poste informatique de la CNC
        var poste = B.Child(mobilier, "Poste_CNC");
        B.Box("Ecran", poste, new Vector3(3.75f, 0.80f + 0.38f, L - 0.25f), new Vector3(0.55f, 0.34f, 0.03f), mNoir);
        B.Box("Pied_Ecran", poste, new Vector3(3.75f, 0.80f + 0.1f, L - 0.22f), new Vector3(0.05f, 0.2f, 0.05f), mNoir);
        B.Box("Clavier", poste, new Vector3(3.75f, 0.81f, L - 0.5f), new Vector3(0.45f, 0.02f, 0.15f), mNoir);
        B.Box("UC", poste, new Vector3(3.75f, 0.22f, L - 0.35f), new Vector3(0.18f, 0.42f, 0.4f), mNoir);
        var poubelle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        poubelle.name = "Poubelle";
        poubelle.transform.SetParent(mobilier, false);
        poubelle.transform.position = new Vector3(1.40f, 0.33f, L - 0.55f);
        poubelle.transform.localScale = new Vector3(0.45f, 0.33f, 0.45f);
        poubelle.GetComponent<Renderer>().sharedMaterial = mNoir;

        // ---------- Machines (prêtes pour MQTT) ----------
        // Paillasse Ouest : façade tournée vers l'intérieur de la salle (+X)
        var rotOuest = Quaternion.Euler(0, 90, 0);
        float xb = 0.40f;
        var um = Machine("Ultimaker", machines, new Vector3(xb, BancH, 1.35f), rotOuest, "ultimaker_s5", "Ultimaker S5", mVoyant);
        Corps(um, new Vector3(0.50f, 0.60f, 0.52f), mPVC);
        Lb(um, "Fenetre_Eclairee", new Vector3(0, 0.33f, 0.262f), new Vector3(0.36f, 0.40f, 0.005f), mLumInterne);
        Lb(um, "Ecran_Tactile", new Vector3(0, 0.08f, 0.262f), new Vector3(0.12f, 0.07f, 0.006f), mNoir);
        Lb(um, "Capot_Acrylique", new Vector3(0, 0.74f, 0), new Vector3(0.50f, 0.28f, 0.50f), mAcrylique);

        var k2 = Machine("Creality_K2", machines, new Vector3(xb, BancH, 2.25f), rotOuest, "creality_k2", "Creality K2 Plus", mVoyant);
        Corps(k2, new Vector3(0.50f, 0.74f, 0.55f), mGrisFonce);
        Lb(k2, "Porte_Fumee", new Vector3(0, 0.37f, 0.276f), new Vector3(0.44f, 0.62f, 0.006f), mVitreFumee);
        Lb(k2, "Ecran", new Vector3(0.12f, 0.70f, 0.28f), new Vector3(0.12f, 0.08f, 0.02f), mNoir);
        Lb(k2, "Module_CFS", new Vector3(0, 0.86f, -0.02f), new Vector3(0.42f, 0.24f, 0.36f), mGrisFonce);
        Lb(k2, "Couvercle_CFS", new Vector3(0, 0.99f, -0.02f), new Vector3(0.42f, 0.03f, 0.36f), mVitreFumee);

        Volumic("Volumic_1", machines, new Vector3(xb, BancH, 3.45f), rotOuest, "volumic_1", 0.55f, mNoir, mVitreFumee, mVert, mAcrylique, mVoyant);
        Volumic("Volumic_2", machines, new Vector3(xb, BancH, 4.10f), rotOuest, "volumic_2", 0.55f, mNoir, mVitreFumee, mVert, mAcrylique, mVoyant);
        Volumic("Volumic_3", machines, new Vector3(xb, BancH, 4.95f), rotOuest, "volumic_3", 0.62f, mNoir, mVitreFumee, mVert, mAcrylique, mVoyant);

        var cais = Machine("Caisson_Noir", machines, new Vector3(xb, BancH, 6.05f), rotOuest, "caisson_noir", "Machine en caisson noir (à identifier)", mVoyant);
        Corps(cais, new Vector3(0.85f, 0.58f, 0.62f), mGrisFonce);
        for (int i = 0; i < 3; i++)
            Lb(cais, "Panneau_" + i, new Vector3(-0.28f + i * 0.28f, 0.29f, 0.312f), new Vector3(0.26f, 0.54f, 0.006f), mVitreFumee);

        // Paillasse Est : façades tournées vers l'Ouest (-X)
        var rotEst = Quaternion.Euler(0, -90, 0);
        Volumic("Volumic_4", machines, new Vector3(W - 0.40f, BancH, 5.15f), rotEst, "volumic_4", 0.48f, mNoir, mVitreFumee, mVert, mAcrylique, mVoyant);
        var thermo = Machine("Thermoformeuse_Mobilor", machines, new Vector3(W - 0.40f, BancH, 3.65f), rotEst, "mobilor_thermoformeuse", "Mobilor (thermoformeuse)", mVoyant);
        Corps(thermo, new Vector3(0.60f, 0.26f, 0.50f), mPVC);
        Lb(thermo, "Bandeau_Bleu", new Vector3(0, 0.235f, 0.252f), new Vector3(0.60f, 0.04f, 0.006f), mBleu);
        Lb(thermo, "Grille", new Vector3(0, 0.05f, 0.252f), new Vector3(0.52f, 0.06f, 0.006f), mGrisFonce);
        Lb(thermo, "Cadre_Haut", new Vector3(0, 0.27f, 0), new Vector3(0.62f, 0.02f, 0.52f), mBleu);
        Lb(thermo, "Bras", new Vector3(0.20f, 0.33f, 0), new Vector3(0.02f, 0.02f, 0.4f), mMetal);

        // CNC Roland MDX-50 sur la table Nord, façade vers le Sud (-Z)
        var cnc = Machine("Roland_MDX50", machines, new Vector3(2.35f, 0.80f, L - 0.40f), Quaternion.Euler(0, 180, 0), "roland_mdx50", "Roland DGSHAPE MDX-50 (4 axes)", mVoyant);
        // Volume réel MDX-50 ~ 0,67 x 0,69 x 0,70 m ; façade = photo de la machine
        Corps(cnc, new Vector3(0.67f, 0.69f, 0.70f), mGrisClair);
        LQuad(cnc, "Facade_Photo", new Vector3(0, 0.69f - 0.263f, 0.353f), new Vector2(0.67f, 0.526f), mFacadeCNC);
        Lb(cnc, "Socle_Bas", new Vector3(0, 0.08f, 0.352f), new Vector3(0.63f, 0.15f, 0.004f), mGrisClair);

        // ---------- Ambiance, sonde, caméra ----------
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.55f, 0.56f, 0.58f);
        RenderSettings.ambientEquatorColor = new Color(0.45f, 0.45f, 0.45f);
        RenderSettings.ambientGroundColor = new Color(0.3f, 0.29f, 0.28f);
        RenderSettings.skybox = null;
        var probeGo = new GameObject("Sonde_Reflexion");
        probeGo.transform.SetParent(eclairage, false);
        probeGo.transform.position = new Vector3(W / 2, 1.5f, L / 2);
        var probe = probeGo.AddComponent<ReflectionProbe>();
        probe.size = new Vector3(W, H, L);
        probe.boxProjection = true;
        probe.mode = ReflectionProbeMode.Realtime;
        probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;

        var camGo = new GameObject("Camera_Visite");
        camGo.tag = "MainCamera";
        camGo.transform.position = new Vector3(W * 0.6f, 1.6f, 0.7f);
        camGo.transform.rotation = Quaternion.Euler(8f, -10f, 0f);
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
        Debug.Log("[FABLAB] Salle 2 construite : " + ScenePath);
    }

    // ================= Aides spécifiques =================
    static Material Transparent(Material m)
    {
        if (m.HasProperty("_Surface")) // URP
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
        }
        else // Built-in Standard
        {
            m.SetFloat("_Mode", 3);
            m.SetInt("_SrcBlend", (int)BlendMode.One); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            m.SetInt("_ZWrite", 0);
            m.DisableKeyword("_ALPHATEST_ON"); m.DisableKeyword("_ALPHABLEND_ON"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
        }
        m.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(m);
        return m;
    }

    // Image de photo affichée derrière une vitre (auto-éclairée pour paraître "vue de l'extérieur")
    static Material Backdrop(string tex, float intensite)
    {
        var m = B.Mat("Vue_" + tex.Replace("Vue_", ""), Color.white, tex, null, 0f, 0f);
        var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/FABLAB/Textures/" + tex + ".jpg");
        if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", t);
        B.SetEmission(m, Color.white * intensite);
        return m;
    }

    static void Fenetre(string name, Transform parent, Vector3 c, Vector2 size, Vector3 inward, Material cadre, Material verre)
    {
        var f = B.Child(parent, name);
        bool alongZ = Mathf.Abs(inward.x) > 0.5f; // vitrage dans un mur Est/Ouest
        Vector3 axis = alongZ ? Vector3.forward : Vector3.right;
        float t = 0.06f, d = E + 0.02f;
        Vector3 dimLong(float a, float b, float c2) => alongZ ? new Vector3(c2, b, a) : new Vector3(a, b, c2);
        B.Box("Traverse_Basse", f, c + Vector3.down * (size.y / 2 - t / 2), dimLong(size.x, t, d), cadre);
        B.Box("Traverse_Haute", f, c + Vector3.up * (size.y / 2 - t / 2), dimLong(size.x, t, d), cadre);
        B.Box("Montant_1", f, c - axis * (size.x / 2 - t / 2), dimLong(t, size.y, d), cadre);
        B.Box("Montant_2", f, c + axis * (size.x / 2 - t / 2), dimLong(t, size.y, d), cadre);
        B.Box("Appui", f, c + Vector3.down * (size.y / 2) + inward * (E / 2 + 0.04f), dimLong(size.x + 0.1f, 0.025f, 0.1f), cadre);
        var vitre = B.Box("Vitre", f, c, dimLong(size.x - 2 * t, size.y - 2 * t, 0.008f), verre);
        Object.DestroyImmediate(vitre.GetComponent<Collider>());
    }

    static void Tuyau(string name, Transform parent, Vector3 c, float diam, float len, Vector3 axis, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = c;
        go.transform.rotation = Quaternion.FromToRotation(Vector3.up, axis);
        go.transform.localScale = new Vector3(diam, len / 2, diam);
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    // Plan de travail + pieds ; le centre est au sol
    static void Paillasse(string name, Transform parent, Vector3 c, Vector2 sz, bool longZ, Material top, Material pieds, float h = BancH)
    {
        var p = B.Child(parent, name);
        B.Box("Plateau", p, c + new Vector3(0, h - 0.02f, 0), new Vector3(sz.x, 0.04f, sz.y), top);
        B.Box("Bandeau", p, c + new Vector3(0, h - 0.07f, 0), new Vector3(sz.x - 0.04f, 0.06f, sz.y - 0.04f), top);
        float len = longZ ? sz.y : sz.x;
        int nb = Mathf.Max(2, Mathf.CeilToInt(len / 1.6f) + 1);
        for (int i = 0; i < nb; i++)
        {
            float t = -len / 2 + 0.04f + i * (len - 0.08f) / (nb - 1);
            foreach (float s in new[] { -1f, 1f })
            {
                float o = s * ((longZ ? sz.x : sz.y) / 2 - 0.04f);
                Vector3 off = longZ ? new Vector3(o, 0, t) : new Vector3(t, 0, o);
                B.Box("Pied_" + i + (s < 0 ? "a" : "b"), p, c + off + Vector3.up * (h - 0.1f) / 2, new Vector3(0.04f, h - 0.1f, 0.04f), pieds);
            }
        }
    }

    // Caisson à 6 tiroirs sur roulettes (largeur 0,40 le long de Z, façade vers +X)
    static void Caisson(string name, Transform parent, Vector3 c, Material corps, Material etiquette, Material roue, float dir = 1f)
    {
        var k = B.Child(parent, name);
        float h = 0.66f;
        B.Box("Corps", k, c + new Vector3(0, 0.05f + h / 2, 0), new Vector3(0.48f, h, 0.42f), corps);
        for (int i = 0; i < 6; i++)
        {
            float y = 0.05f + 0.06f + i * (h - 0.06f) / 6f;
            B.Box("Tiroir_" + i, k, c + new Vector3(dir * 0.245f, y + 0.045f, 0), new Vector3(0.01f, 0.095f, 0.40f), corps);
            B.Box("Etiquette_" + i, k, c + new Vector3(dir * 0.252f, y + 0.075f, 0), new Vector3(0.004f, 0.012f, 0.08f), etiquette);
        }
        foreach (var dz in new[] { -0.17f, 0.17f })
            foreach (var dx in new[] { -0.19f, 0.19f })
                B.Box("Roulette", k, c + new Vector3(dx, 0.025f, dz), new Vector3(0.04f, 0.05f, 0.04f), roue);
    }

    // Racine d'une machine : pivot au centre de la base, façade vers +Z local
    static Transform Machine(string name, Transform parent, Vector3 pos, Quaternion rot, string id, string modele, Material voyantMat)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = rot;
        var mf = go.AddComponent<MachineFablab>();
        mf.id = id;
        mf.modele = modele;
        mf.topicMqtt = "fablab/salle2/" + id;
        return go.transform;
    }

    static void Corps(Transform machine, Vector3 size, Material m)
    {
        var body = Lb(machine, "Corps", new Vector3(0, size.y / 2, 0), size, m);
        machine.gameObject.AddComponent<BoxCollider>().center = new Vector3(0, size.y / 2, 0);
        machine.GetComponent<BoxCollider>().size = size;
        Object.DestroyImmediate(body.GetComponent<Collider>());
        // voyant d'état en haut à droite de la façade
        var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/FABLAB/Materials/Voyant_Etat.mat");
        var v = Lb(machine, "Voyant_Etat", new Vector3(size.x / 2 - 0.04f, size.y - 0.04f, size.z / 2 + 0.006f), new Vector3(0.03f, 0.03f, 0.01f), mat);
        Object.DestroyImmediate(v.GetComponent<Collider>());
        machine.GetComponent<MachineFablab>().voyant = v.GetComponent<Renderer>();
    }

    // Quad texturé en coordonnées locales, tourné vers +Z local (façade d'une machine)
    static void LQuad(Transform parent, string name, Vector3 local, Vector2 size, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.Euler(0, 180, 0);
        go.transform.localScale = new Vector3(size.x, size.y, 1);
        go.GetComponent<Renderer>().sharedMaterial = m;
    }

    static void Tabouret(string name, Transform parent, Vector3 c, Material assise, Material pieds)
    {
        var t = B.Child(parent, name);
        Tuyau("Assise", t, c + Vector3.up * 0.66f, 0.34f, 0.04f, Vector3.up, assise);
        foreach (var dx in new[] { -0.13f, 0.13f })
            foreach (var dz in new[] { -0.13f, 0.13f })
                B.Box("Pied", t, c + new Vector3(dx, 0.32f, dz), new Vector3(0.025f, 0.64f, 0.025f), pieds);
        B.Box("Repose_Pieds_1", t, c + new Vector3(0, 0.25f, -0.13f), new Vector3(0.26f, 0.02f, 0.02f), pieds);
        B.Box("Repose_Pieds_2", t, c + new Vector3(0, 0.25f, 0.13f), new Vector3(0.26f, 0.02f, 0.02f), pieds);
    }

    // Boîte en coordonnées locales (pour les objets tournés)
    static GameObject Lb(Transform parent, string name, Vector3 local, Vector3 size, Material m)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.AddComponent<MeshFilter>().sharedMesh = B.BoxMesh(size, local);
        go.AddComponent<MeshRenderer>().sharedMaterial = m;
        go.AddComponent<BoxCollider>().size = size;
        return go;
    }

    static void Volumic(string name, Transform parent, Vector3 pos, Quaternion rot, string id, float taille, Material noir, Material vitre, Material vert, Material acryl, Material voyant)
    {
        var v = Machine(name, parent, pos, rot, id, "Volumic", voyant);
        float h = taille * 0.85f;
        Corps(v, new Vector3(taille, h, taille), noir);
        Lb(v, "Porte_Vitree", new Vector3(0, h / 2, taille / 2 + 0.003f), new Vector3(taille - 0.08f, h - 0.1f, 0.005f), vitre);
        Lb(v, "Plateau", new Vector3(0, h * 0.35f, 0), new Vector3(taille - 0.12f, 0.01f, taille - 0.12f), B.Mat("Metal_Chrome", new Color(0.8f, 0.8f, 0.8f), null, null, 1f, 0.85f, 1f, 1f));
        Lb(v, "Tete_Verte", new Vector3(0.05f, h * 0.7f, 0), new Vector3(0.08f, 0.08f, 0.08f), vert);
        Lb(v, "Axe_X", new Vector3(0, h * 0.7f, 0), new Vector3(taille - 0.1f, 0.02f, 0.02f), vert);
        Lb(v, "Ecran", new Vector3(0, 0.05f, taille / 2 + 0.006f), new Vector3(0.1f, 0.05f, 0.006f), vert);
        float hc = 0.28f;
        Lb(v, "Capot_Acrylique", new Vector3(0, h + hc / 2, 0), new Vector3(taille - 0.02f, hc, taille - 0.02f), acryl);
        foreach (var sx in new[] { -1f, 1f })
            foreach (var sz in new[] { -1f, 1f })
                Lb(v, "Coin_Vert", new Vector3(sx * (taille / 2 - 0.03f), h + hc - 0.02f, sz * (taille / 2 - 0.03f)), new Vector3(0.05f, 0.04f, 0.05f), vert);
    }
}
