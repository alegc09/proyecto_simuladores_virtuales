using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Regadera: mientras se sostiene inclinada (la boquilla apunta hacia abajo) sale agua,
/// y si cae sobre el árbol plantado lo va regando.
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class Regadera : MonoBehaviour
{
    [Tooltip("Punta de la boquilla; su eje Z apunta hacia donde sale el agua.")]
    public Transform boquilla;
    public ParticleSystem agua;
    public ActividadArbol objetivo;

    [Tooltip("Qué tan hacia abajo debe apuntar la boquilla para verter (0 = horizontal, 1 = vertical).")]
    [Range(-0.5f, 1f)] public float umbralInclinacion = -0.05f;

    [Tooltip("Distancia horizontal (m del mundo) desde la boquilla al árbol para que el agua le llegue.")]
    public float radioAcierto = 6f;

    private XRGrabInteractable grab;

    private void Awake()
    {
        grab = GetComponent<XRGrabInteractable>();
        if (agua != null) agua.Stop();
    }

    private void Update()
    {
        bool vertiendo = grab.isSelected && boquilla != null && boquilla.forward.y < umbralInclinacion;

        if (agua != null)
        {
            if (vertiendo && !agua.isPlaying) agua.Play();
            else if (!vertiendo && agua.isPlaying) agua.Stop();
        }

        if (vertiendo && objetivo != null && objetivo.PuedeRegar &&
            UtilRecorrido.DistanciaPlana(boquilla.position, objetivo.PosicionArbol) <= radioAcierto)
        {
            objetivo.Regar(Time.deltaTime);
        }
    }
}
