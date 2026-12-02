using System;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Actividad genérica "lleva estos residuos a estos receptores": separación de residuos,
/// composta, limpieza del parque y entrega al camión. Se completa cuando todos los residuos
/// requeridos fueron recibidos. Opcionalmente tiene un tiempo límite (con puntos extra)
/// y un relleno visual que crece con el progreso (por ejemplo, la composta).
/// </summary>
public class ActividadEntrega : MonoBehaviour
{
    public Estacion estacion;
    public Receptor[] receptores;
    public Residuo[] requeridos;

    [Tooltip("Texto del contador en la pantalla, por ejemplo 'Residuos separados'.")]
    public string etiqueta = "Residuos";

    [Tooltip("Segundos para ganar puntos extra (0 = sin tiempo).")]
    public float tiempoLimite = 0f;
    public int puntosExtra = 50;

    [Tooltip("Objeto que crece en altura con el progreso (opcional).")]
    public Transform relleno;
    public float alturaRellenoMax = 1f;

    public UnityEvent alTerminar = new UnityEvent();

    private int entregados;
    private float inicio = -1f;
    private bool terminado;

    private void OnEnable()
    {
        foreach (Receptor r in receptores)
            if (r != null) r.Recibido += AlRecibir;
    }

    private void OnDisable()
    {
        foreach (Receptor r in receptores)
            if (r != null) r.Recibido -= AlRecibir;
    }

    private void Start()
    {
        ActualizarRelleno();
    }

    private void AlRecibir(Residuo r)
    {
        if (terminado || Array.IndexOf(requeridos, r) < 0) return;
        entregados++;
        ActualizarRelleno();
        ActualizarHUD();
        if (entregados >= requeridos.Length) Terminar();
    }

    private void Update()
    {
        if (terminado || estacion == null || estacion.Estado != EstadoEstacion.Activa) return;
        if (inicio < 0f && estacion.JugadorDentro) inicio = Time.time;
        if (inicio >= 0f) ActualizarHUD();
    }

    private void Terminar()
    {
        terminado = true;
        if (tiempoLimite > 0f && inicio >= 0f && Time.time - inicio <= tiempoLimite)
            estacion.puntos += puntosExtra;
        HUDAxo.Instancia?.MostrarEstado("");
        alTerminar.Invoke();
        estacion.Completar();
    }

    private void ActualizarRelleno()
    {
        if (relleno == null) return;
        float k = requeridos.Length > 0 ? (float)entregados / requeridos.Length : 0f;
        Vector3 s = relleno.localScale;
        relleno.localScale = new Vector3(s.x, Mathf.Max(0.001f, alturaRellenoMax * k), s.z);
        relleno.gameObject.SetActive(k > 0f);
    }

    private void ActualizarHUD()
    {
        if (HUDAxo.Instancia == null) return;
        string texto = $"{etiqueta}: {entregados} de {requeridos.Length}";
        if (tiempoLimite > 0f && inicio >= 0f)
        {
            float resta = tiempoLimite - (Time.time - inicio);
            texto += resta > 0f
                ? $"   ·   Tiempo: {(int)resta / 60}:{(int)resta % 60:00}"
                : "   ·   ¡Sin bono de tiempo, pero termina!";
        }
        HUDAxo.Instancia.MostrarEstado(texto);
    }
}
