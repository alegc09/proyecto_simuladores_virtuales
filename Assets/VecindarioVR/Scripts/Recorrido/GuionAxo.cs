using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class EstacionGuion
{
    public int numero;
    public string titulo;
    public string letrero;
    public string[] llamado;
    public string[] intro;
    public string[] pistas;
    public string[] exito;
}

[Serializable]
public class LineaSuelta
{
    public string id;
    public string texto;
}

[Serializable]
public class DatosGuion
{
    public string voz;
    public int velocidad;
    public EstacionGuion[] estaciones;
    public string[] consejos;
    public LineaSuelta[] generales;
}

/// <summary>
/// Acceso al guion de Axo (Resources/Axo/guion.json) y a sus audios (Resources/Axo/Voces/&lt;id&gt;.wav).
/// Los id siguen el mismo esquema que Herramientas/GenerarVocesAxo.ps1.
/// </summary>
public static class GuionAxo
{
    private static DatosGuion datos;
    private static Dictionary<string, string> textos;
    private static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    public static DatosGuion Datos
    {
        get { Cargar(); return datos; }
    }

    public static void Cargar(bool forzar = false)
    {
        if (datos != null && !forzar) return;

        TextAsset ta = Resources.Load<TextAsset>("Axo/guion");
        if (ta == null)
        {
            Debug.LogError("[Axo] No se encontró Resources/Axo/guion.json");
            datos = new DatosGuion { estaciones = new EstacionGuion[0], consejos = new string[0], generales = new LineaSuelta[0] };
        }
        else
        {
            datos = JsonUtility.FromJson<DatosGuion>(ta.text);
        }

        textos = new Dictionary<string, string>();
        clips.Clear();
        foreach (EstacionGuion e in datos.estaciones ?? new EstacionGuion[0])
        {
            Agregar(e.numero, "llamado", e.llamado);
            Agregar(e.numero, "intro", e.intro);
            Agregar(e.numero, "pista", e.pistas);
            Agregar(e.numero, "exito", e.exito);
        }
        if (datos.consejos != null)
            for (int k = 0; k < datos.consejos.Length; k++) textos["consejo_" + k] = datos.consejos[k];
        if (datos.generales != null)
            foreach (LineaSuelta g in datos.generales) textos[g.id] = g.texto;
    }

    private static void Agregar(int numero, string tipo, string[] lista)
    {
        if (lista == null) return;
        for (int k = 0; k < lista.Length; k++) textos[Id(numero, tipo, k)] = lista[k];
    }

    public static string Id(int numero, string tipo, int k) => $"e{numero}_{tipo}_{k}";

    /// <summary>Ids de una lista de la estación (tipo: llamado, intro, pista, exito).</summary>
    public static List<string> Ids(int numero, string tipo)
    {
        Cargar();
        var ids = new List<string>();
        for (int k = 0; textos.ContainsKey(Id(numero, tipo, k)); k++) ids.Add(Id(numero, tipo, k));
        return ids;
    }

    public static int CantidadConsejos
    {
        get { Cargar(); return datos.consejos?.Length ?? 0; }
    }

    public static EstacionGuion Estacion(int numero)
    {
        Cargar();
        foreach (EstacionGuion e in datos.estaciones)
            if (e.numero == numero) return e;
        return null;
    }

    public static string Texto(string id)
    {
        Cargar();
        return textos.TryGetValue(id, out string t) ? t : null;
    }

    public static AudioClip Clip(string id)
    {
        if (clips.TryGetValue(id, out AudioClip c)) return c;
        c = Resources.Load<AudioClip>("Axo/Voces/" + id);
        clips[id] = c;
        return c;
    }
}
