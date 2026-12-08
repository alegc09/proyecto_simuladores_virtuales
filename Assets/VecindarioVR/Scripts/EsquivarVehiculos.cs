using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Vehículos en movimiento (el eco-bus durante el viaje, el camión cuando se va) para que los NPCs y los
/// perritos se hagan a un lado en lugar de ser atravesados. El vehículo se registra al empezar a moverse
/// y se quita al terminar; cada NPC pregunta cuánto debe apartarse con <see cref="Empuje"/>.
/// </summary>
public static class EsquivarVehiculos
{
    private struct Vehiculo
    {
        public Transform t;
        public float minDer, maxDer, minAde, maxAde; // extensión (m del mundo) en sus ejes derecha/adelante
    }

    private static readonly List<Vehiculo> vehiculos = new List<Vehiculo>();

    public static void Registrar(Transform t)
    {
        if (t == null) return;
        Quitar(t);
        var v = new Vehiculo { t = t, minDer = -1f, maxDer = 1f, minAde = -1f, maxAde = 1f };
        bool primero = true;
        foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
        {
            if (r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer) continue;
            Bounds lb = r.localBounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = lb.center + Vector3.Scale(lb.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector3 d = r.transform.TransformPoint(esquina) - t.position;
                float der = Vector3.Dot(d, t.right), ade = Vector3.Dot(d, t.forward);
                if (primero)
                {
                    v.minDer = v.maxDer = der;
                    v.minAde = v.maxAde = ade;
                    primero = false;
                }
                v.minDer = Mathf.Min(v.minDer, der);
                v.maxDer = Mathf.Max(v.maxDer, der);
                v.minAde = Mathf.Min(v.minAde, ade);
                v.maxAde = Mathf.Max(v.maxAde, ade);
            }
        }
        vehiculos.Add(v);
    }

    public static void Quitar(Transform t)
    {
        vehiculos.RemoveAll(v => v.t == null || v.t == t);
    }

    /// <summary>
    /// Desplazamiento (horizontal) que saca 'pos' del paso de los vehículos, con 'margen' alrededor y
    /// 'adelante' metros extra por delante de cada vehículo (para apartarse antes de que llegue). Cero si no estorba.
    /// </summary>
    public static Vector3 Empuje(Vector3 pos, float margen, float adelante)
    {
        Vector3 total = Vector3.zero;
        for (int i = vehiculos.Count - 1; i >= 0; i--)
        {
            Vehiculo v = vehiculos[i];
            if (v.t == null)
            {
                vehiculos.RemoveAt(i);
                continue;
            }
            if (!v.t.gameObject.activeInHierarchy) continue;
            Vector3 der = v.t.right;
            der.y = 0f;
            der.Normalize();
            Vector3 ade = new Vector3(-der.z, 0f, der.x); // adelante horizontal
            Vector3 d = pos + total - v.t.position;
            float ld = Vector3.Dot(d, der), la = Vector3.Dot(d, ade);
            if (la < v.minAde - margen || la > v.maxAde + adelante) continue;
            if (ld < v.minDer - margen || ld > v.maxDer + margen) continue;
            float haciaDer = v.maxDer + margen - ld;
            float haciaIzq = ld - (v.minDer - margen);
            total += haciaDer < haciaIzq ? der * haciaDer : -der * haciaIzq;
        }
        return total;
    }
}
