using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

/// <summary>
/// Estación 5 · Cuidado del agua: cerrar la llave que gotea (botón) y colocar el tambo
/// bajo el canalón (socket) para captar agua de lluvia. Se completa al hacer ambas cosas.
/// </summary>
public class ActividadAgua : MonoBehaviour
{
    public Estacion estacion;

    [Header("Llave")]
    public ParticleSystem goteo;
    public Transform perilla;

    [Header("Captación de lluvia")]
    public XRSocketInteractor lugarTambo;
    public XRGrabInteractable tambo;
    public ParticleSystem chorroCanalon;
    [Tooltip("Relleno de agua dentro del tambo (se escala en Y de 0 a 1).")]
    public Transform aguaTambo;
    public float segundosLlenado = 3f;

    private bool llaveCerrada;
    private bool tamboLleno;

    private void OnEnable()
    {
        if (lugarTambo != null) lugarTambo.selectEntered.AddListener(AlColocarTambo);
    }

    private void OnDisable()
    {
        if (lugarTambo != null) lugarTambo.selectEntered.RemoveListener(AlColocarTambo);
    }

    private void Start()
    {
        if (chorroCanalon != null) chorroCanalon.Stop();
        if (aguaTambo != null) aguaTambo.gameObject.SetActive(false);
    }

    private bool Activa => estacion != null && estacion.Estado == EstadoEstacion.Activa;

    /// <summary>Lo llama el botón de la perilla.</summary>
    public void CerrarLlave()
    {
        if (!Activa || llaveCerrada) return;
        llaveCerrada = true;
        if (goteo != null) goteo.Stop();
        if (perilla != null) perilla.Rotate(0f, 90f, 0f, Space.Self);
        estacion.NotificarProgreso();
        Revisar();
    }

    private void AlColocarTambo(SelectEnterEventArgs args)
    {
        if (tamboLleno || tambo == null || args.interactableObject.transform != tambo.transform) return;
        StartCoroutine(Llenar());
    }

    private IEnumerator Llenar()
    {
        tamboLleno = true;
        if (chorroCanalon != null) chorroCanalon.Play();
        if (aguaTambo != null)
        {
            aguaTambo.gameObject.SetActive(true);
            Vector3 s = aguaTambo.localScale;
            for (float t = 0f; t < segundosLlenado; t += Time.deltaTime)
            {
                aguaTambo.localScale = new Vector3(s.x, Mathf.Lerp(0.01f, 1f, t / segundosLlenado), s.z);
                yield return null;
            }
            aguaTambo.localScale = new Vector3(s.x, 1f, s.z);
        }
        if (chorroCanalon != null) chorroCanalon.Stop();
        estacion?.NotificarProgreso();
        Revisar();
    }

    private void Update()
    {
        if (!Activa || !estacion.JugadorDentro) return;
        HUDAxo.Instancia?.MostrarEstado(
            $"Llave cerrada: {(llaveCerrada ? "sí" : "no")}   ·   Tambo con agua: {(tamboLleno ? "sí" : "no")}");
    }

    private void Revisar()
    {
        if (!llaveCerrada || !tamboLleno || !Activa) return;
        HUDAxo.Instancia?.MostrarEstado("");
        estacion.Completar();
    }
}
