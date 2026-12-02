using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public enum TipoResiduo { Organico, PapelCarton, PlasticoLata, Vidrio, Basura, Bolsa }

/// <summary>
/// Objeto agarrable que se puede depositar en un <see cref="Receptor"/> (bote, compostera, camión...).
/// </summary>
[RequireComponent(typeof(XRGrabInteractable))]
public class Residuo : MonoBehaviour
{
    public TipoResiduo tipo;

    public bool Entregado { get; private set; }

    private XRGrabInteractable grab;

    public XRGrabInteractable Grab
    {
        get
        {
            if (grab == null) grab = GetComponent<XRGrabInteractable>();
            return grab;
        }
    }

    public bool Sostenido => Grab != null && Grab.isSelected;

    /// <summary>Se "absorbe" hacia el receptor (se encoge y desaparece).</summary>
    public void MarcarEntregado(Transform destino)
    {
        if (Entregado) return;
        Entregado = true;
        StartCoroutine(Absorber(destino));
    }

    private IEnumerator Absorber(Transform destino)
    {
        Grab.enabled = false;
        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;

        Vector3 desde = transform.position;
        Vector3 escala = transform.localScale;
        const float duracion = 0.45f;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float k = t / duracion;
            transform.position = Vector3.Lerp(desde, destino.position, k);
            transform.localScale = Vector3.Lerp(escala, escala * 0.1f, k * k);
            yield return null;
        }
        gameObject.SetActive(false);
    }
}
