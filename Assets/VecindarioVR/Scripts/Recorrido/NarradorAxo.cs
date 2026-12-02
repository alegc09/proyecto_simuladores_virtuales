using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Voz de Axo: reproduce líneas del guion en cola y muestra los subtítulos en el HUD.
/// Si una línea no tiene audio, el subtítulo se muestra el tiempo suficiente para leerlo.
/// </summary>
[RequireComponent(typeof(AudioSource))]
public class NarradorAxo : MonoBehaviour
{
    public static NarradorAxo Instancia { get; private set; }

    [Tooltip("Pausa entre una línea y la siguiente.")]
    public float pausaEntreLineas = 0.4f;

    [Tooltip("Tono de la voz (1 = normal). Un poco más alto suena más amigable.")]
    [Range(0.8f, 1.3f)] public float tono = 1.05f;

    [Tooltip("Caracteres por segundo para calcular cuánto dura un subtítulo sin audio.")]
    public float caracteresPorSegundo = 15f;

    public event Action<string> LineaTerminada;

    /// <summary>Momento (Time.time) en que Axo terminó de hablar por última vez.</summary>
    public float UltimaVezQueHablo { get; private set; }

    public bool Hablando => actual != null || cola.Count > 0;

    private AudioSource fuente;
    private readonly Queue<string> cola = new Queue<string>();
    private string actual;
    private float finActual;
    private float siguientePermitido;

    private void Awake()
    {
        Instancia = this;
        fuente = GetComponent<AudioSource>();
        fuente.playOnAwake = false;
        fuente.spatialBlend = 0f; // la voz del guía se escucha igual en todas partes
    }

    private void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
    }

    public void Decir(string id, bool interrumpir = false)
    {
        if (interrumpir) Callar();
        if (GuionAxo.Texto(id) == null)
        {
            Debug.LogWarning("[Axo] No existe la línea '" + id + "' en el guion.");
            return;
        }
        cola.Enqueue(id);
    }

    public void Decir(IEnumerable<string> ids, bool interrumpir = false)
    {
        if (interrumpir) Callar();
        foreach (string id in ids) Decir(id);
    }

    public void Callar()
    {
        cola.Clear();
        if (actual != null)
        {
            fuente.Stop();
            Terminar();
        }
    }

    private void Update()
    {
        if (actual != null)
        {
            if (Time.time >= finActual) Terminar();
            return;
        }

        if (cola.Count > 0 && Time.time >= siguientePermitido)
            Reproducir(cola.Dequeue());
    }

    private void Reproducir(string id)
    {
        actual = id;
        string texto = GuionAxo.Texto(id);
        AudioClip clip = GuionAxo.Clip(id);
        float duracion;

        if (clip != null)
        {
            fuente.pitch = tono;
            fuente.clip = clip;
            fuente.Play();
            duracion = clip.length / Mathf.Max(0.1f, tono);
        }
        else
        {
            duracion = Mathf.Max(2.5f, texto.Length / caracteresPorSegundo);
        }

        finActual = Time.time + duracion + 0.15f;
        if (HUDAxo.Instancia != null) HUDAxo.Instancia.MostrarSubtitulo(texto);
    }

    private void Terminar()
    {
        string id = actual;
        actual = null;
        siguientePermitido = Time.time + pausaEntreLineas;
        UltimaVezQueHablo = Time.time;
        if (cola.Count == 0 && HUDAxo.Instancia != null) HUDAxo.Instancia.OcultarSubtitulo();
        LineaTerminada?.Invoke(id);
    }
}
