using System;
using UnityEngine;

/// <summary>
/// Zona (trigger) que recibe residuos: un bote, la compostera, la parte trasera del camión...
/// Si el residuo es del tipo correcto lo absorbe; si no, lo regresa a su lugar y Axo explica.
/// </summary>
[RequireComponent(typeof(Collider))]
public class Receptor : MonoBehaviour
{
    public TipoResiduo[] aceptados = { TipoResiduo.Basura };

    [Tooltip("Hacia dónde se absorben los residuos (por defecto, este objeto).")]
    public Transform puntoAbsorcion;

    [Tooltip("Estación a la que pertenece. Si no está activa, el receptor no hace nada.")]
    public Estacion estacion;

    [Tooltip("Línea del guion que dice Axo al rechazar un residuo. Vacío = pista según el tipo del residuo.")]
    public string lineaRechazo = "";

    [Tooltip("Sonido opcional al recibir un residuo.")]
    public AudioSource sonido;

    public event Action<Residuo> Recibido;

    private float ultimoRechazo = -999f;

    private void Awake()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    public bool Acepta(TipoResiduo tipo) => Array.IndexOf(aceptados, tipo) >= 0;

    private void OnTriggerStay(Collider other)
    {
        Residuo r = other.GetComponentInParent<Residuo>();
        if (r == null || r.Entregado || r.Sostenido) return;
        if (estacion != null && estacion.Estado != EstadoEstacion.Activa) return;

        if (Acepta(r.tipo))
        {
            r.MarcarEntregado(puntoAbsorcion != null ? puntoAbsorcion : transform);
            if (sonido != null) sonido.Play();
            if (estacion != null) estacion.NotificarProgreso();
            Recibido?.Invoke(r);
        }
        else
        {
            Rechazar(r);
        }
    }

    private void Rechazar(Residuo r)
    {
        ReaparecerSiCae volver = r.GetComponent<ReaparecerSiCae>();
        if (volver != null) volver.Reaparecer();

        if (Time.time - ultimoRechazo < 2.5f || NarradorAxo.Instancia == null) return;
        ultimoRechazo = Time.time;

        string pista = !string.IsNullOrEmpty(lineaRechazo) ? lineaRechazo : PistaPorTipo(r.tipo);
        NarradorAxo.Instancia.Decir("gen_fallo", true);
        if (pista != null) NarradorAxo.Instancia.Decir(pista);
    }

    private static string PistaPorTipo(TipoResiduo t)
    {
        switch (t)
        {
            case TipoResiduo.Organico: return "gen_pista_organico";
            case TipoResiduo.PapelCarton: return "gen_pista_papel";
            case TipoResiduo.PlasticoLata: return "gen_pista_plastico";
            case TipoResiduo.Vidrio: return "gen_pista_vidrio";
            default: return null;
        }
    }
}
