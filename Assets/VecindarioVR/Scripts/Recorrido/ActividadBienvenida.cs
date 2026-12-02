using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Estación 0 · Bienvenida: se completa cuando el jugador agarra y suelta la lata
/// y lanza la pelota (que recorra cierta distancia después de soltarla).
/// </summary>
public class ActividadBienvenida : MonoBehaviour
{
    public Estacion estacion;
    public XRGrabInteractable lata;
    public XRGrabInteractable pelota;

    [Tooltip("Metros que debe recorrer la pelota después de soltarla para contar como lanzamiento.")]
    public float distanciaLanzamiento = 1.5f;

    private bool lataLista;
    private bool pelotaLista;

    private void OnEnable()
    {
        if (lata != null)
        {
            lata.selectEntered.AddListener(AlAgarrar);
            lata.selectExited.AddListener(AlSoltarLata);
        }
        if (pelota != null)
        {
            pelota.selectEntered.AddListener(AlAgarrar);
            pelota.selectExited.AddListener(AlSoltarPelota);
        }
    }

    private void OnDisable()
    {
        if (lata != null)
        {
            lata.selectEntered.RemoveListener(AlAgarrar);
            lata.selectExited.RemoveListener(AlSoltarLata);
        }
        if (pelota != null)
        {
            pelota.selectEntered.RemoveListener(AlAgarrar);
            pelota.selectExited.RemoveListener(AlSoltarPelota);
        }
    }

    private bool Activa => estacion != null && estacion.Estado == EstadoEstacion.Activa;

    private void AlAgarrar(SelectEnterEventArgs args)
    {
        if (Activa) estacion.NotificarProgreso();
    }

    private void AlSoltarLata(SelectExitEventArgs args)
    {
        if (!Activa || args.isCanceled) return;
        lataLista = true;
        estacion.NotificarProgreso();
        Revisar();
    }

    private void AlSoltarPelota(SelectExitEventArgs args)
    {
        if (!Activa || args.isCanceled) return;
        StartCoroutine(MedirLanzamiento());
    }

    private IEnumerator MedirLanzamiento()
    {
        Vector3 inicio = pelota.transform.position;
        float fin = Time.time + 2.5f;
        while (Time.time < fin && !pelota.isSelected)
        {
            if (UtilRecorrido.DistanciaPlana(inicio, pelota.transform.position) >= distanciaLanzamiento)
            {
                pelotaLista = true;
                estacion.NotificarProgreso();
                Revisar();
                yield break;
            }
            yield return null;
        }
    }

    private void Revisar()
    {
        if (lataLista && pelotaLista) estacion.Completar();
    }
}
