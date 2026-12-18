// Visite de la salle (éditeur, PC et WebGL).
// Clic gauche : capturer la souris (Échap pour la libérer) | Clic droit maintenu : regarder sans capturer
// ZQSD / WASD / flèches : se déplacer | Maj : courir | F : mode vol | Espace / C : monter / descendre en vol
// R : revenir au point de départ | H : afficher / masquer l'aide | L : lumière | 1, 2 : changer de salle
using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class FablabFlyCamera : MonoBehaviour
{
    public float vitesse = 1.6f;
    public float sensibilite = 0.12f;
    public float hauteurYeux = 1.6f;

    CharacterController cc;
    EclairageFablab eclairage;
    float yaw, pitch, vy;
    bool vol, aide = true, init;
    Vector3 depart; Quaternion departRot;

    void Start()
    {
        cc = GetComponent<CharacterController>();
        if (cc == null) cc = gameObject.AddComponent<CharacterController>();
        cc.height = 1.7f;
        cc.radius = 0.22f;
        cc.center = new Vector3(0, 0.85f - hauteurYeux, 0); // pieds au sol, yeux à 1,60 m
        cc.stepOffset = 0.25f;
        cc.slopeLimit = 50f;
        cc.skinWidth = 0.02f;
        if (!init)
        {
            depart = transform.position; departRot = transform.rotation; init = true;
            eclairage = EclairageFablab.Trouver();
#if UNITY_WEBGL && !UNITY_EDITOR
            // Navigateur : on garde les ombres seulement sur 2 lumières pour rester fluide
            int n = 0;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (l.type == LightType.Point && n++ >= 2) l.shadows = LightShadows.None;
#endif
        }
        var e = transform.eulerAngles;
        yaw = e.y; pitch = e.x > 180 ? e.x - 360 : e.x;
    }

    void Update()
    {
        Vector2 look = Vector2.zero;
        Vector3 move = Vector3.zero;
        bool lmbDown = false, rmb = false, fast = false, esc = false, up = false, down = false;
        bool toggleVol = false, reset = false, toggleAide = false, toggleLum = false; int salle = 0;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current; var mouse = Mouse.current;
        if (mouse != null)
        {
            lmbDown = mouse.leftButton.wasPressedThisFrame;
            rmb = mouse.rightButton.isPressed;
            look = mouse.delta.ReadValue();
        }
        if (kb != null)
        {
            // touches physiques : W = Z en AZERTY, A = Q
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.z += 1;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.z -= 1;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1;
            fast = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            esc = kb.escapeKey.wasPressedThisFrame;
            up = kb.spaceKey.isPressed; down = kb.cKey.isPressed;
            toggleVol = kb.fKey.wasPressedThisFrame;
            reset = kb.rKey.wasPressedThisFrame;
            toggleAide = kb.hKey.wasPressedThisFrame;
            toggleLum = kb.lKey.wasPressedThisFrame;
            if (kb.digit1Key.wasPressedThisFrame || kb.numpad1Key.wasPressedThisFrame) salle = 1;
            if (kb.digit2Key.wasPressedThisFrame || kb.numpad2Key.wasPressedThisFrame) salle = 2;
        }
#else
        lmbDown = Input.GetMouseButtonDown(0);
        rmb = Input.GetMouseButton(1);
        look = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 8f;
        move = new Vector3(Input.GetAxisRaw("Horizontal"), 0, Input.GetAxisRaw("Vertical"));
        if (Input.GetKey(KeyCode.Z)) move.z = 1;   // AZERTY
        if (Input.GetKey(KeyCode.Q)) move.x = -1;
        fast = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        esc = Input.GetKeyDown(KeyCode.Escape);
        up = Input.GetKey(KeyCode.Space); down = Input.GetKey(KeyCode.C);
        toggleVol = Input.GetKeyDown(KeyCode.F);
        reset = Input.GetKeyDown(KeyCode.R);
        toggleAide = Input.GetKeyDown(KeyCode.H);
        toggleLum = Input.GetKeyDown(KeyCode.L);
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) salle = 1;
        if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) salle = 2;
#endif
        // Capture de la souris (clic gauche en dehors du panneau d'aide)
        if (lmbDown && !SourisSurAide()) { Cursor.lockState = CursorLockMode.Locked; Cursor.visible = false; }
        if (esc) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
        if (toggleVol) { vol = !vol; vy = 0; }
        if (toggleAide) Afficher(!aide);
        if (toggleLum && eclairage != null) eclairage.Basculer();
        if (posModifiee && Time.unscaledTime - tModif > 0.5f) { posModifiee = false; SauverPosition(); }
        if (salle > 0) ChargerSalle(salle);
        if (reset)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(depart, departRot);
            cc.enabled = true;
            Start();
        }

        if (Cursor.lockState == CursorLockMode.Locked || rmb)
        {
            yaw += look.x * sensibilite;
            pitch = Mathf.Clamp(pitch - look.y * sensibilite, -85f, 85f);
            transform.rotation = Quaternion.Euler(pitch, yaw, 0);
        }

        // Déplacement horizontal (on ne "plonge" pas en regardant le sol)
        Vector3 fwd = Quaternion.Euler(0, yaw, 0) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0, yaw, 0) * Vector3.right;
        Vector3 dir = Vector3.ClampMagnitude(fwd * move.z + right * move.x, 1f) * vitesse * (fast ? 2.2f : 1f);
        if (vol)
            dir.y = ((up ? 1 : 0) - (down ? 1 : 0)) * vitesse;
        else
        {
            vy = cc.isGrounded ? -1f : vy - 9.81f * Time.deltaTime;
            dir.y = vy;
        }
        cc.Move(dir * Time.deltaTime);
    }

    static void ChargerSalle(int n)
    {
        string nom = n == 1 ? "Salle_FABLAB" : "Salle2_FABLAB";
        if (SceneManager.GetActiveScene().name != nom && Application.CanStreamedLevelBeLoaded(nom))
            SceneManager.LoadScene(nom);
    }

    // ---------- Aide à l'écran : fenêtre déplaçable, aimantée aux bords, masquable ----------
    Rect zoneAide = new Rect(10, 10, 340, 210);
    bool posChargee, posModifiee;
    float tModif;
    const string PrefX = "FABLAB_AideX", PrefY = "FABLAB_AideY", PrefVis = "FABLAB_AideVisible";

    bool SourisSurAide()
    {
#if ENABLE_INPUT_SYSTEM
        Vector2 m = Mouse.current != null ? Mouse.current.position.ReadValue() : Vector2.zero;
#else
        Vector2 m = Input.mousePosition;
#endif
        var p = new Vector2(m.x, Screen.height - m.y);
        return aide ? zoneAide.Contains(p) : BoutonAide().Contains(p);
    }

    Rect BoutonAide() => new Rect(zoneAide.x, zoneAide.y, 70, 24);

    void OnGUI()
    {
        if (!posChargee)
        {
            zoneAide.x = PlayerPrefs.GetFloat(PrefX, 10);
            zoneAide.y = PlayerPrefs.GetFloat(PrefY, 10);
            aide = PlayerPrefs.GetInt(PrefVis, 1) == 1;
            posChargee = true;
        }
        if (!aide)
        {
            // petit bouton discret, à l'endroit où était la fenêtre
            if (GUI.Button(BoutonAide(), "? Aide")) Afficher(true);
            return;
        }
        var avant = zoneAide.position;
        zoneAide = GUI.Window(4242, zoneAide, FenetreAide, "Visite du FABLAB  (glisser pour déplacer)");
        // garder dans l'écran et aimanter aux bords (à moins de 25 px)
        const float aimant = 25f;
        zoneAide.x = Mathf.Clamp(zoneAide.x, 0, Mathf.Max(0, Screen.width - zoneAide.width));
        zoneAide.y = Mathf.Clamp(zoneAide.y, 0, Mathf.Max(0, Screen.height - zoneAide.height));
        if (zoneAide.x < aimant) zoneAide.x = 0;
        if (zoneAide.y < aimant) zoneAide.y = 0;
        if (Screen.width - zoneAide.xMax < aimant) zoneAide.x = Screen.width - zoneAide.width;
        if (Screen.height - zoneAide.yMax < aimant) zoneAide.y = Screen.height - zoneAide.height;
        if (zoneAide.position != avant) { posModifiee = true; tModif = Time.unscaledTime; }
    }

    void FenetreAide(int id)
    {
        if (GUI.Button(new Rect(zoneAide.width - 24, 2, 20, 16), "x")) Afficher(false);
        GUILayout.Space(4);
        GUILayout.Label("Clic dans la vue : regarder (Échap pour libérer la souris)");
        GUILayout.Label("ZQSD / WASD / flèches : avancer — Maj : courir");
        GUILayout.Label("F : mode vol " + (vol ? "ACTIF (Espace / C)" : "inactif"));
        GUILayout.Label("R : retour au départ — H : masquer / afficher l'aide");
        GUILayout.Label("L : allumer / éteindre la lumière");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("Salle 1")) ChargerSalle(1);
        if (GUILayout.Button("Salle 2")) ChargerSalle(2);
        if (eclairage != null && GUILayout.Button(eclairage.allume ? "Éteindre" : "Allumer")) eclairage.Basculer();
        GUILayout.EndHorizontal();
        GUI.DragWindow(); // toute la fenêtre sert de poignée
    }

    void Afficher(bool v)
    {
        aide = v;
        PlayerPrefs.SetInt(PrefVis, v ? 1 : 0);
        PlayerPrefs.Save();
    }

    void SauverPosition()
    {
        PlayerPrefs.SetFloat(PrefX, zoneAide.x);
        PlayerPrefs.SetFloat(PrefY, zoneAide.y);
        PlayerPrefs.Save();
    }

    void OnDisable() => SauverPosition();
}
