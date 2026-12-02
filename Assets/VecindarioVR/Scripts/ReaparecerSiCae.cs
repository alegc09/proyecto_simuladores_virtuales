using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Regresa el objeto a su posición inicial si cae por debajo del terreno o si
/// se aleja demasiado (por ejemplo, al lanzar la pelota muy lejos).
/// No actúa mientras el objeto está agarrado o colocado en un socket.
/// </summary>
public class ReaparecerSiCae : MonoBehaviour
{
    [Tooltip("Metros por debajo de la posición inicial a partir de los cuales reaparece.")]
    public float alturaMinima = 5f;

    [Tooltip("Distancia máxima desde la posición inicial antes de reaparecer.")]
    public float distanciaMaxima = 60f;

    private Vector3 posicionInicial;
    private Quaternion rotacionInicial;
    private Rigidbody rb;
    private XRBaseInteractable interactable;

    private void Start()
    {
        posicionInicial = transform.position;
        rotacionInicial = transform.rotation;
        rb = GetComponent<Rigidbody>();
        interactable = GetComponent<XRBaseInteractable>();
    }

    private void Update()
    {
        if (interactable != null && interactable.isSelected) return;

        if (transform.position.y < posicionInicial.y - alturaMinima ||
            Vector3.Distance(transform.position, posicionInicial) > distanciaMaxima)
        {
            Reaparecer();
        }
    }

    public void Reaparecer()
    {
        if (rb != null && !rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        transform.SetPositionAndRotation(posicionInicial, rotacionInicial);
        if (rb != null)
        {
            rb.position = posicionInicial;
            rb.rotation = rotacionInicial;
        }
    }
}
