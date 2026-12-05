using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Rutas que van SOLO por la carretera (superficies de EasyRoads3D, "Road Network").
/// Divide el mapa en celdas; una celda es "calle" si un rayo vertical choca con una superficie de carretera.
/// A* sobre esas celdas, prefiriendo el centro de la calle. Se usa en el editor para el eco-bus.
/// </summary>
public class CaminoPorCalles
{
    private readonly float celda;
    private readonly List<Collider> calles = new List<Collider>();
    private readonly Dictionary<Vector2Int, float> alturas = new Dictionary<Vector2Int, float>(); // NaN = no es calle

    public int CantidadSuperficies => calles.Count;

    public CaminoPorCalles(float celda)
    {
        this.celda = celda;
        foreach (Collider c in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
        {
            if (c.isTrigger || !c.enabled) continue;
            if (EsSuperficieDeCalle(c.transform)) calles.Add(c);
        }
    }

    /// <summary>
    /// Cualquier collider activo dentro de "Road Network" (EasyRoads3D). Las mallas "surface" suelen tener el
    /// collider desactivado; la carretera que se ve y se pisa es el objeto de cada camino (Camino 1, Camino 2...).
    /// </summary>
    private static bool EsSuperficieDeCalle(Transform t)
    {
        for (Transform p = t; p != null; p = p.parent)
            if (p.name == "Road Network") return true;
        return false;
    }

    // ------------------------------------------------------------------
    // Consultas
    // ------------------------------------------------------------------

    public Vector2Int Celda(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / celda), Mathf.RoundToInt(p.z / celda));

    public Vector3 Centro(Vector2Int c) => new Vector3(c.x * celda, Altura(c), c.y * celda);

    public bool EsCalle(Vector2Int c) => !float.IsNaN(Altura(c));

    public bool EsCalle(Vector3 p) => !float.IsNaN(AlturaEn(p));

    private float Altura(Vector2Int c)
    {
        if (alturas.TryGetValue(c, out float h)) return h;
        h = AlturaEn(new Vector3(c.x * celda, 0f, c.y * celda));
        alturas[c] = h;
        return h;
    }

    /// <summary>Altura de la carretera en (x, z), o NaN si ahí no hay carretera.</summary>
    public float AlturaEn(Vector3 p)
    {
        var rayo = new Ray(new Vector3(p.x, 5000f, p.z), Vector3.down);
        float mejor = float.NaN;
        foreach (Collider c in calles)
            if (c.Raycast(rayo, out RaycastHit hit, 10000f) && (float.IsNaN(mejor) || hit.point.y > mejor))
                mejor = hit.point.y;
        return mejor;
    }

    /// <summary>Punto de carretera más cercano a p (centro de una celda), buscando en anillos crecientes.</summary>
    public bool MasCercana(Vector3 p, float radioMax, out Vector3 punto)
    {
        Vector2Int c0 = Celda(p);
        int anillos = Mathf.CeilToInt(radioMax / celda);
        for (int r = 0; r <= anillos; r++)
        {
            float mejorD = float.PositiveInfinity;
            Vector2Int mejor = default;
            for (int dx = -r; dx <= r; dx++)
            {
                for (int dz = -r; dz <= r; dz++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    var c = new Vector2Int(c0.x + dx, c0.y + dz);
                    if (!EsCalle(c)) continue;
                    float d = (new Vector2(c.x, c.y) * celda - new Vector2(p.x, p.z)).sqrMagnitude;
                    if (d < mejorD) { mejorD = d; mejor = c; }
                }
            }
            if (!float.IsPositiveInfinity(mejorD))
            {
                punto = Centro(mejor);
                return true;
            }
        }
        punto = p;
        return false;
    }

    /// <summary>Dirección de la calle en p (eje principal de las celdas de calle cercanas).</summary>
    public Vector3 Direccion(Vector3 p, int radioCeldas = 4)
    {
        Vector2Int c0 = Celda(p);
        var pts = new List<Vector2>();
        for (int dx = -radioCeldas; dx <= radioCeldas; dx++)
            for (int dz = -radioCeldas; dz <= radioCeldas; dz++)
                if (dx * dx + dz * dz <= radioCeldas * radioCeldas && EsCalle(new Vector2Int(c0.x + dx, c0.y + dz)))
                    pts.Add(new Vector2(dx, dz));
        if (pts.Count < 3) return Vector3.forward;

        Vector2 m = Vector2.zero;
        foreach (Vector2 v in pts) m += v;
        m /= pts.Count;
        float sxx = 0f, szz = 0f, sxz = 0f;
        foreach (Vector2 v in pts)
        {
            Vector2 d = v - m;
            sxx += d.x * d.x; szz += d.y * d.y; sxz += d.x * d.y;
        }
        float ang = 0.5f * Mathf.Atan2(2f * sxz, sxx - szz);
        return new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)).normalized;
    }

    /// <summary>Bordes de la calle a los lados de p (perpendicular a dir): distancia a la izquierda y a la derecha.</summary>
    public void Bordes(Vector3 p, Vector3 dir, out float izquierda, out float derecha, float maximo)
    {
        Vector3 der = new Vector3(dir.z, 0f, -dir.x);
        float paso = celda * 0.25f;
        derecha = 0f;
        while (derecha < maximo && EsCalle(p + der * (derecha + paso))) derecha += paso;
        izquierda = 0f;
        while (izquierda < maximo && EsCalle(p - der * (izquierda + paso))) izquierda += paso;
    }

    // ------------------------------------------------------------------
    // A*
    // ------------------------------------------------------------------

    /// <summary>
    /// Puntos intermedios (sin inicio ni fin) por la calle desde 'desde' hasta 'hasta', o null si no hay camino.
    /// 'prohibida' permite bloquear celdas (por ejemplo, detrás del autobús para que no dé vuelta en U).
    /// </summary>
    public List<Vector3> Buscar(Vector3 desde, Vector3 hasta, System.Func<Vector3, bool> prohibida = null,
        int maxExpansiones = 300000)
    {
        Vector2Int a = Celda(desde), b = Celda(hasta);
        if (a == b) return new List<Vector3>();

        // Las celdas fuera de la calle pero pegadas a ella se permiten (muy caras) para cruzar huecos entre tramos.
        bool Libre(Vector2Int c) => c == a || c == b ||
                                    ((EsCalle(c) || CercaDeCalle(c)) && (prohibida == null || !prohibida(Centro(c))));

        var abiertos = new SortedSet<(float f, int id, Vector2Int c)>(
            Comparer<(float f, int id, Vector2Int c)>.Create((x, y) => x.f != y.f ? x.f.CompareTo(y.f) : x.id.CompareTo(y.id)));
        var g = new Dictionary<Vector2Int, float> { [a] = 0f };
        var padre = new Dictionary<Vector2Int, Vector2Int>();
        int contador = 0;
        abiertos.Add((H(a, b), contador++, a));

        var vecinos = new[]
        {
            new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
            new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
        };

        bool encontrado = false;
        int expansiones = 0;
        while (abiertos.Count > 0 && expansiones++ < maxExpansiones)
        {
            var actual = abiertos.Min;
            abiertos.Remove(actual);
            Vector2Int c = actual.c;
            if (c == b) { encontrado = true; break; }
            float gc = g[c];
            if (actual.f > gc + H(c, b) + 0.001f) continue;

            foreach (Vector2Int d in vecinos)
            {
                Vector2Int n = c + d;
                if (!Libre(n)) continue;
                bool diagonal = d.x != 0 && d.y != 0;
                if (diagonal && (!Libre(new Vector2Int(c.x + d.x, c.y)) || !Libre(new Vector2Int(c.x, c.y + d.y)))) continue;
                float peso = EsCalle(n) ? 1f + Orilla(n) : 30f; // preferir el centro de la calle; fuera de ella, casi nunca
                float costo = gc + (diagonal ? 1.4142f : 1f) * peso;
                if (g.TryGetValue(n, out float gn) && gn <= costo) continue;
                g[n] = costo;
                padre[n] = c;
                abiertos.Add((costo + H(n, b), contador++, n));
            }
        }
        if (!encontrado) return null;

        var celdas = new List<Vector2Int> { b };
        for (Vector2Int c = b; c != a; c = padre[c]) celdas.Add(padre[c]);
        celdas.Reverse();

        // Suavizar: saltar puntos mientras la línea recta siga sobre la calle (con un margen a los lados).
        var suaves = new List<Vector2Int> { a };
        int i = 0;
        while (i < celdas.Count - 1)
        {
            int j = Mathf.Min(celdas.Count - 1, i + 40);
            while (j > i + 1 && !LineaEnCalle(celdas[i], celdas[j])) j--;
            suaves.Add(celdas[j]);
            i = j;
        }

        var puntos = new List<Vector3>();
        for (int k = 1; k < suaves.Count - 1; k++) puntos.Add(Centro(suaves[k]));
        return puntos;
    }

    private readonly Dictionary<Vector2Int, bool> cercanas = new Dictionary<Vector2Int, bool>();

    /// <summary>¿Hay calle a 2 celdas o menos? (para cruzar huecos pequeños entre tramos de carretera).</summary>
    private bool CercaDeCalle(Vector2Int c)
    {
        if (cercanas.TryGetValue(c, out bool r)) return r;
        r = false;
        for (int dx = -2; dx <= 2 && !r; dx++)
            for (int dz = -2; dz <= 2 && !r; dz++)
                if ((dx != 0 || dz != 0) && EsCalle(new Vector2Int(c.x + dx, c.y + dz))) r = true;
        cercanas[c] = r;
        return r;
    }

    /// <summary>0 en el centro de la calle, hasta 3 junto a la orilla (según cuántas celdas vecinas no son calle).</summary>
    private float Orilla(Vector2Int c)
    {
        int fuera = 0;
        for (int dx = -2; dx <= 2; dx++)
            for (int dz = -2; dz <= 2; dz++)
                if (!EsCalle(new Vector2Int(c.x + dx, c.y + dz))) fuera++;
        return 3f * fuera / 24f;
    }

    private bool LineaEnCalle(Vector2Int a, Vector2Int b)
    {
        Vector3 pa = Centro(a), pb = Centro(b);
        Vector3 dir = pb - pa;
        dir.y = 0f;
        float largo = dir.magnitude;
        if (largo < 0.001f) return true;
        dir /= largo;
        Vector3 lado = new Vector3(dir.z, 0f, -dir.x) * celda * 0.6f;
        int pasos = Mathf.CeilToInt(largo / (celda * 0.5f));
        for (int s = 1; s < pasos; s++)
        {
            Vector3 p = Vector3.Lerp(pa, pb, s / (float)pasos);
            if (!EsCalle(p) || !EsCalle(p + lado) || !EsCalle(p - lado)) return false;
        }
        return true;
    }

    private static float H(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
    }
}
