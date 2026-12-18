// Commande de l'éclairage du plafond d'une salle (dalles LED / réglettes + leurs lumières).
// Aujourd'hui : touche L (voir FablabFlyCamera). Demain : un client MQTT appellera SetAllume(true/false)
// à la réception d'un message sur topicMqtt (ex. "fablab/salle2/lumiere" avec "ON" / "OFF").
using System.Collections.Generic;
using UnityEngine;

public class EclairageFablab : MonoBehaviour
{
    [Tooltip("Topic MQTT de commande, ex : fablab/salle1/lumiere")] public string topicMqtt = "";
    public bool allume = true;
    [Range(0f, 1f), Tooltip("Lumière ambiante restante quand c'est éteint")] public float ambianceEteinte = 0.25f;

    readonly List<Light> lumieres = new List<Light>();
    readonly List<Renderer> diffuseurs = new List<Renderer>();
    readonly Dictionary<Renderer, Color> emissionsOrigine = new Dictionary<Renderer, Color>();
    Color ambSky, ambEq, ambGround;
    MaterialPropertyBlock mpb;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    public static EclairageFablab Trouver()
    {
        var e = FindAnyObjectByType<EclairageFablab>();
        if (e != null) return e;
        var parent = GameObject.Find("Eclairage");
        if (parent == null) return null;
        e = parent.AddComponent<EclairageFablab>();
        e.topicMqtt = "fablab/" + (UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("Salle2") ? "salle2" : "salle1") + "/lumiere";
        return e;
    }

    void Awake()
    {
        mpb = new MaterialPropertyBlock();
        foreach (var l in GetComponentsInChildren<Light>(true))
            if (l.type == LightType.Point) lumieres.Add(l); // la lumière du jour (spot) n'est pas commandée
        foreach (var r in GetComponentsInChildren<Renderer>(true))
        {
            var m = r.sharedMaterial;
            if (m != null && m.HasProperty(EmissionId) && m.IsKeywordEnabled("_EMISSION"))
            {
                diffuseurs.Add(r);
                emissionsOrigine[r] = m.GetColor(EmissionId);
            }
        }
        ambSky = RenderSettings.ambientSkyColor;
        ambEq = RenderSettings.ambientEquatorColor;
        ambGround = RenderSettings.ambientGroundColor;
    }

    public void Basculer() => SetAllume(!allume);

    public void SetAllume(bool on)
    {
        allume = on;
        foreach (var l in lumieres) if (l != null) l.enabled = on;
        foreach (var r in diffuseurs)
        {
            if (r == null) continue;
            r.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionId, on ? emissionsOrigine[r] : Color.black);
            r.SetPropertyBlock(mpb);
        }
        float k = on ? 1f : ambianceEteinte;
        RenderSettings.ambientSkyColor = ambSky * k;
        RenderSettings.ambientEquatorColor = ambEq * k;
        RenderSettings.ambientGroundColor = ambGround * k;
        foreach (var p in FindObjectsByType<ReflectionProbe>(FindObjectsSortMode.None))
            if (p.mode == UnityEngine.Rendering.ReflectionProbeMode.Realtime) p.RenderProbe();
    }
}
