// Composant posé sur chaque machine de la scène. Il servira de point d'entrée pour la liaison MQTT :
// un futur client MQTT pourra retrouver la machine par son topic et appeler SetEtat(...).
using UnityEngine;

public enum EtatMachine { Inconnu, Arret, Attente, EnMarche, Erreur }

public class MachineFablab : MonoBehaviour
{
    [Tooltip("Identifiant unique de la machine")] public string id = "";
    [Tooltip("Marque / modèle")] public string modele = "";
    [Tooltip("Topic MQTT de base, ex : fablab/salle2/ultimaker")] public string topicMqtt = "";
    public EtatMachine etat = EtatMachine.Inconnu;
    [Tooltip("Renderer du voyant d'état (coloré selon l'état)")] public Renderer voyant;

    static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
    static readonly int ColorId = Shader.PropertyToID("_Color");
    static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    MaterialPropertyBlock mpb;

    void OnEnable() => Appliquer();
    void OnValidate() => Appliquer();

    public void SetEtat(EtatMachine nouvelEtat)
    {
        etat = nouvelEtat;
        Appliquer();
    }

    public static Color CouleurEtat(EtatMachine e) => e switch
    {
        EtatMachine.EnMarche => new Color(0.1f, 0.9f, 0.2f),
        EtatMachine.Attente => new Color(1f, 0.75f, 0.1f),
        EtatMachine.Erreur => new Color(1f, 0.1f, 0.1f),
        EtatMachine.Arret => new Color(0.3f, 0.3f, 0.3f),
        _ => new Color(0.2f, 0.5f, 1f),
    };

    void Appliquer()
    {
        if (voyant == null) return;
        mpb ??= new MaterialPropertyBlock();
        var c = CouleurEtat(etat);
        voyant.GetPropertyBlock(mpb);
        mpb.SetColor(BaseColor, c);
        mpb.SetColor(ColorId, c);
        mpb.SetColor(Emission, c * 2f);
        voyant.SetPropertyBlock(mpb);
    }
}
