using System.Collections;
using UnityEngine;

/// <summary>
/// Estación 7: cuando se entregan todas las bolsas, el camión toca la bocina y se va.
/// Conéctalo al evento "Al Terminar" de ActividadEntrega.
/// </summary>
public class CamionSeVa : MonoBehaviour
{
    public AudioSource bocina;
    [Tooltip("Distancia (m del mundo) que avanza antes de desaparecer.")]
    public float distancia = 150f;
    public float duracion = 6f;
    [Tooltip("Dirección (mundo) en la que avanza. Cero = hacia su eje Z.")]
    public Vector3 direccion;

    public void Irse()
    {
        StartCoroutine(Avanzar());
    }

    private IEnumerator Avanzar()
    {
        if (bocina != null) bocina.Play();
        yield return new WaitForSeconds(1f);
        EsquivarVehiculos.Registrar(transform); // los NPCs se apartan a su paso
        Vector3 desde = transform.position;
        Vector3 dir = direccion.sqrMagnitude > 0.001f ? direccion.normalized : transform.forward;
        Vector3 hasta = desde + dir * distancia;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float k = t / duracion;
            transform.position = Vector3.Lerp(desde, hasta, k * k); // arranca despacio
            yield return null;
        }
        EsquivarVehiculos.Quitar(transform);
        gameObject.SetActive(false);
    }
}
