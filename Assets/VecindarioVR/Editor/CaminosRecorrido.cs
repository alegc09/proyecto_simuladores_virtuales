using System.Collections.Generic;
using UnityEngine;
using S = VecindarioVRSetup;

/// <summary>
/// Calcula, en el editor, caminos que rodean casas, montañas, árboles y objetos entre dos puntos
/// (A* sobre una cuadrícula), para que las flechas del recorrido no atraviesen nada.
/// El resultado son puntos intermedios que se guardan en Estacion.caminoDesdeAnterior.
/// </summary>
public class CaminosRecorrido
{
    private readonly float celda;
    private readonly float alturaPueblo;
    private readonly float toleranciaAltura;
    private readonly HashSet<Collider> ignorar;
    private readonly System.Func<Vector3, Vector3, bool> hayArbol;
    private readonly Dictionary<Vector2Int, bool> bloqueadas = new Dictionary<Vector2Int, bool>();
    private readonly Vector3 mitadCelda;

    /// <param name="celda">Tamaño de celda (m del mundo).</param>
    /// <param name="holgura">Distancia mínima (m del mundo) que el camino deja a los obstáculos.</param>
    /// <param name="altoRevision">Altura (m del mundo) en la que se buscan obstáculos.</param>
    public CaminosRecorrido(float celda, float holgura, float altoRevision, float alturaPueblo, float toleranciaAltura,
        HashSet<Collider> ignorar, System.Func<Vector3, Vector3, bool> hayArbol)
    {
        this.celda = celda;
        this.alturaPueblo = alturaPueblo;
        this.toleranciaAltura = toleranciaAltura;
        this.ignorar = ignorar;
        this.hayArbol = hayArbol;
        mitadCelda = new Vector3(celda * 0.5f + holgura, altoRevision * 0.5f, celda * 0.5f + holgura);
    }

    /// <summary>Puntos intermedios (sin incluir inicio ni fin), o null si no hay camino.</summary>
    public List<Vector3> Buscar(Vector3 desde, Vector3 hasta, int maxExpansiones = 250000)
    {
        Vector2Int a = Celda(desde), b = Celda(hasta);
        if (a == b) return new List<Vector3>();

        var abiertos = new SortedSet<(float f, int id, Vector2Int c)>(
            Comparer<(float f, int id, Vector2Int c)>.Create((x, y) =>
                x.f != y.f ? x.f.CompareTo(y.f) : x.id.CompareTo(y.id)));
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
            if (actual.f > gc + H(c, b) + 0.001f) continue; // entrada vieja

            foreach (Vector2Int d in vecinos)
            {
                Vector2Int n = c + d;
                if (n != b && Bloqueada(n)) continue;
                bool diagonal = d.x != 0 && d.y != 0;
                if (diagonal && (Bloqueada(new Vector2Int(c.x + d.x, c.y)) || Bloqueada(new Vector2Int(c.x, c.y + d.y))))
                    continue; // no cortar esquinas
                float costo = gc + (diagonal ? 1.4142f : 1f);
                if (g.TryGetValue(n, out float gn) && gn <= costo) continue;
                g[n] = costo;
                padre[n] = c;
                abiertos.Add((costo + H(n, b), contador++, n));
            }
        }
        if (!encontrado) return null;

        // Reconstruir y suavizar (quitar puntos cuando hay línea libre).
        var celdas = new List<Vector2Int> { b };
        for (Vector2Int c = b; c != a; c = padre[c]) celdas.Add(padre[c]);
        celdas.Reverse();

        var suaves = new List<Vector2Int> { a };
        int i = 0;
        while (i < celdas.Count - 1)
        {
            int j = celdas.Count - 1;
            while (j > i + 1 && !LineaLibre(celdas[i], celdas[j])) j--;
            suaves.Add(celdas[j]);
            i = j;
        }

        var puntos = new List<Vector3>();
        for (int k = 1; k < suaves.Count - 1; k++)
        {
            Vector3 p = Centro(suaves[k]);
            p.y = S.Suelo(p);
            puntos.Add(p);
        }
        return puntos;
    }

    private float H(Vector2Int a, Vector2Int b)
    {
        int dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
        return Mathf.Max(dx, dy) + 0.4142f * Mathf.Min(dx, dy);
    }

    private bool LineaLibre(Vector2Int a, Vector2Int b)
    {
        Vector2 pa = a, pb = b;
        int pasos = Mathf.CeilToInt(Vector2.Distance(pa, pb) * 2f);
        for (int s = 1; s < pasos; s++)
        {
            Vector2 p = Vector2.Lerp(pa, pb, s / (float)pasos);
            // revisar las celdas que toca el punto (con margen)
            int x0 = Mathf.FloorToInt(p.x - 0.35f + 0.5f), x1 = Mathf.FloorToInt(p.x + 0.35f + 0.5f);
            int y0 = Mathf.FloorToInt(p.y - 0.35f + 0.5f), y1 = Mathf.FloorToInt(p.y + 0.35f + 0.5f);
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++)
                    if (Bloqueada(new Vector2Int(x, y))) return false;
        }
        return true;
    }

    private Vector2Int Celda(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / celda), Mathf.RoundToInt(p.z / celda));

    private Vector3 Centro(Vector2Int c) => new Vector3(c.x * celda, 0f, c.y * celda);

    private bool Bloqueada(Vector2Int c)
    {
        if (bloqueadas.TryGetValue(c, out bool b)) return b;
        Vector3 p = Centro(c);
        float h = S.AlturaTerreno(p);
        if (Terrain.activeTerrains.Length > 0 && (float.IsNaN(h) || Mathf.Abs(h - alturaPueblo) > toleranciaAltura))
            b = true; // fuera del terreno, cerro o montaña
        else
        {
            p.y = float.IsNaN(h) ? S.Suelo(p) : h;
            b = !S.Despejado(p, mitadCelda, Quaternion.identity, ignorar) || hayArbol(p, mitadCelda);
        }
        bloqueadas[c] = b;
        return b;
    }
}
