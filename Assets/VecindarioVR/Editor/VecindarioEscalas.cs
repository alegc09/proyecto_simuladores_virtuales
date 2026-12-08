using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 8. Ajustar tamaño de casas y objetos".
/// El jugador VR está escalado ×5, así que un objeto "se ve" de (alto en el mundo / 5) metros.
/// Las casas y los objetos del pueblo se pusieron con escalas distintas (×3, ×5, ×10…) y varios se ven
/// enormes. Este menú mide cada uno en metros humanos y lo ajusta a una altura realista, escalándolo
/// desde el centro de su base (no se hunde ni flota, y no se mueve de lugar).
/// Antes de aplicar muestra la lista de cambios. Después vuelve a acomodar los paneles solares.
/// No toca lo creado por las herramientas (estaciones, zona de prácticas, NPCs, paneles, eco-bus).
/// </summary>
public static class VecindarioEscalas
{
    private const float K = S.Escala;

    /// <summary>Margen: si el objeto ya está dentro de ±20 % de su altura ideal, no se toca.</summary>
    private const float Tolerancia = 0.2f;

    // Casas: entre 1 y 2 pisos.
    private const float CasaMin = 5f, CasaMax = 8f;

    /// <summary>Objetos del pueblo y su altura real aproximada (m).</summary>
    private static readonly (string patron, string tipo, float alto)[] Objetos =
    {
        (@"^LampPost-\d+$", "Postes de luz", 5f),
        (@"^TrafficLight-\d+$", "Semáforos", 4.5f),
        (@"^(RoadSigns-\d+|StreetSign-\d+)$", "Señales de calle", 2.8f),
        (@"^Trash bin \d+$|^TrashCan$", "Botes de basura", 1.0f),
        (@"^Trash box \d+", "Contenedores de basura", 1.4f),
        (@"^Recycle 1 bin", "Botes de reciclaje", 1.1f),
        (@"^Trash bag \d+", "Bolsas de basura", 0.7f),
        (@"^TrafficCones$", "Conos", 0.7f),
        (@"^RoadBollard-\d+$", "Bolardos", 1.0f),
        (@"^RoadBarrier-\d+$", "Barreras", 1.1f),
        (@"^GSDRoadConBarrel", "Barriles de obra", 1.0f),
        (@"^(corgi|pug)$", "Perros pequeños", 0.4f),
        (@"^cur$", "Perros medianos", 0.6f),
        (@"^Walking$", "Personas caminando", 1.7f),
    };

    /// <summary>Lo que crean las herramientas ya está en metros humanos: no se toca.</summary>
    private static readonly string[] Excluir =
    {
        VecindarioRecorridoSetup.NombreRecorrido, S.NombreZona, VecindarioNPCs.NombreRaiz,
        VecindarioPanelesSolares.NombreRaiz, VecindarioEcoBusSetup.NombreBusRuta, VecindarioEcoBusSetup.NombreBusViaje,
        "XR Origin (XR Rig)",
    };

    private class Cambio
    {
        public Transform t;
        public string tipo;
        public float altoActual, altoNuevo;
        public bool esCasa;
        public float Factor => altoNuevo / altoActual;
    }

    [MenuItem(S.Menu + "8. Ajustar tamaño de casas y objetos", priority = 8)]
    public static void Ajustar()
    {
        List<Cambio> cambios = Calcular(out List<Cambio> bien);
        if (cambios.Count == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                $"Todo está ya de un tamaño realista ({bien.Count} objetos revisados). No hay nada que ajustar.", "OK");
            return;
        }

        // Resumen para el usuario (las casas una por una; lo demás por tipo).
        var sb = new StringBuilder();
        var casas = cambios.Where(c => c.esCasa).ToList();
        if (casas.Count > 0)
        {
            sb.AppendLine("CASAS (alto como lo ve el jugador):");
            foreach (Cambio c in casas)
                sb.AppendLine($"  {c.t.name}: {c.altoActual:0.#} m → {c.altoNuevo:0.#} m");
        }
        var otros = cambios.Where(c => !c.esCasa).GroupBy(c => c.tipo).ToList();
        if (otros.Count > 0)
        {
            sb.AppendLine("\nOTROS OBJETOS:");
            foreach (var g in otros)
                sb.AppendLine($"  {g.Key} ({g.Count()}): {g.Min(c => c.altoActual):0.#}–{g.Max(c => c.altoActual):0.#} m → {g.First().altoNuevo:0.#} m");
        }
        Debug.Log("[Vecindario VR] Ajuste de tamaños propuesto:\n" + string.Join("\n",
            cambios.Select(c => $"{RutaJerarquia(c.t)}: {c.altoActual:0.##} m → {c.altoNuevo:0.##} m (×{c.Factor:0.###})")));

        if (!EditorUtility.DisplayDialog("Vecindario VR — Ajustar tamaños",
                sb + $"\n{bien.Count} objeto(s) ya tienen un tamaño realista y no se tocan.\n" +
                "Se puede deshacer con Ctrl+Z. ¿Aplicar?", "Aplicar", "Cancelar"))
            return;

        Undo.SetCurrentGroupName("Ajustar tamaño de casas y objetos");
        int grupo = Undo.GetCurrentGroup();
        foreach (Cambio c in cambios) Escalar(c.t, c.Factor);
        Physics.SyncTransforms();

        // Los paneles solares estaban sobre los techos anteriores.
        int paneles = casas.Count > 0 ? VecindarioPanelesSolares.Reacomodar() : -1;

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());

        EditorUtility.DisplayDialog("Vecindario VR",
            $"Listo: se ajustaron {cambios.Count} objeto(s) ({casas.Count} casa(s)).\n" +
            (paneles >= 0 ? $"Los paneles solares se volvieron a colocar sobre los techos ({paneles} casa(s)).\n" : "") +
            "\nLa lista completa está en la consola. Si alguno quedó raro, ajústalo con su Scale en el Inspector " +
            "o deshaz con Ctrl+Z.\nGuarda la escena (Ctrl+S).", "OK");
    }

    // ------------------------------------------------------------------

    private static List<Cambio> Calcular(out List<Cambio> bien)
    {
        var cambios = new List<Cambio>();
        bien = new List<Cambio>();
        var regex = Objetos.Select(o => (re: new Regex(o.patron, RegexOptions.IgnoreCase), o.tipo, o.alto)).ToArray();

        foreach (Transform t in S.TodosLosObjetos())
        {
            if (!t.gameObject.activeInHierarchy || Excluido(t)) continue;
            string nombre = Regex.Replace(t.name, @"\s*\(\d+\)$", "");

            Cambio c = null;
            if (S.EsCasa(t))
            {
                c = new Cambio { t = t, tipo = "Casas", esCasa = true };
            }
            else
            {
                foreach (var r in regex)
                    if (r.re.IsMatch(nombre))
                    {
                        c = new Cambio { t = t, tipo = r.tipo, altoNuevo = r.alto };
                        break;
                    }
            }
            if (c == null || TieneAncestroElegido(t, cambios, bien)) continue;

            Bounds b = S.Limites(t.gameObject);
            c.altoActual = b.size.y / K;
            if (c.altoActual < 0.01f) continue;
            if (c.esCasa) c.altoNuevo = Mathf.Clamp(c.altoActual, CasaMin, CasaMax);

            if (Mathf.Abs(c.altoActual - c.altoNuevo) / c.altoNuevo > Tolerancia) cambios.Add(c);
            else bien.Add(c);
        }
        return cambios;
    }

    private static bool Excluido(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (Excluir.Contains(p.name) || p.name.StartsWith("Estacion ")) return true;
        return false;
    }

    /// <summary>Si un padre ya se va a ajustar (o ya se revisó), sus hijos no se cuentan por separado.</summary>
    private static bool TieneAncestroElegido(Transform t, List<Cambio> a, List<Cambio> b)
    {
        for (Transform p = t.parent; p != null; p = p.parent)
            if (a.Any(c => c.t == p) || b.Any(c => c.t == p)) return true;
        return false;
    }

    /// <summary>Escala desde el centro de la base: el objeto sigue apoyado en el mismo lugar.</summary>
    private static void Escalar(Transform t, float factor)
    {
        Bounds b = S.Limites(t.gameObject);
        Vector3 basePunto = new Vector3(b.center.x, b.min.y, b.center.z);
        Undo.RecordObject(t, "Ajustar tamaño");
        t.localScale *= factor;
        t.position = basePunto + (t.position - basePunto) * factor;
    }

    private static string RutaJerarquia(Transform t)
    {
        string r = t.name;
        for (Transform p = t.parent; p != null; p = p.parent) r = p.name + "/" + r;
        return r;
    }
}
