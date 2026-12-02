using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Estación 3 · Plantar un árbol: colocar el arbolito en el hoyo (socket) y regarlo con la
/// regadera hasta que crezca.
/// </summary>
public class ActividadArbol : MonoBehaviour
{
    public Estacion estacion;
    public XRSocketInteractor hoyo;
    public XRGrabInteractable arbolito;

    [Tooltip("Árbol fijo que aparece en el hoyo al plantar (empieza desactivado).")]
    public Transform arbolPlantado;

    [Tooltip("Escala local final del árbol plantado al crecer.")]
    public float escalaFinal = 1f;

    public float segundosDeRiego = 3f;
    public float segundosDeCrecimiento = 3f;

    public bool Plantado { get; private set; }
    public bool PuedeRegar => Plantado && !creciendo;
    public Vector3 PosicionArbol => arbolPlantado != null ? arbolPlantado.position : transform.position;

    private float riego;
    private bool creciendo;

    private void OnEnable()
    {
        if (hoyo != null) hoyo.selectEntered.AddListener(AlColocar);
    }

    private void OnDisable()
    {
        if (hoyo != null) hoyo.selectEntered.RemoveListener(AlColocar);
    }

    private void AlColocar(SelectEnterEventArgs args)
    {
        if (Plantado || arbolito == null || args.interactableObject.transform != arbolito.transform) return;
        StartCoroutine(Plantar());
    }

    private IEnumerator Plantar()
    {
        Plantado = true;
        yield return null;
        arbolito.gameObject.SetActive(false);
        hoyo.socketActive = false;
        arbolPlantado.gameObject.SetActive(true);
        estacion?.NotificarProgreso();
        HUDAxo.Instancia?.MostrarEstado("¡Plantado! Ahora riégalo con la regadera");
    }

    public void Regar(float dt)
    {
        if (!PuedeRegar || estacion == null || estacion.Estado != EstadoEstacion.Activa) return;
        riego += dt;
        estacion.NotificarProgreso();
        HUDAxo.Instancia?.MostrarEstado($"Riego: {Mathf.Clamp01(riego / segundosDeRiego) * 100f:0} %");
        if (riego >= segundosDeRiego) StartCoroutine(Crecer());
    }

    private IEnumerator Crecer()
    {
        creciendo = true;
        Vector3 desde = arbolPlantado.localScale;
        Vector3 hasta = Vector3.one * escalaFinal;
        for (float t = 0f; t < segundosDeCrecimiento; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / segundosDeCrecimiento);
            arbolPlantado.localScale = Vector3.Lerp(desde, hasta, k);
            yield return null;
        }
        arbolPlantado.localScale = hasta;
        HUDAxo.Instancia?.MostrarEstado("");
        estacion.Completar();
    }
}
