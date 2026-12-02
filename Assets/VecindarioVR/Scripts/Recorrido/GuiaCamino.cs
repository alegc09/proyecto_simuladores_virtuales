using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Guía visual del recorrido: flechas brillantes en el suelo desde la estación anterior
/// hasta la siguiente, y un faro (flecha flotante + haz de luz) sobre la estación activa.
/// Si un punto del camino es una plataforma de teletransporte (VRPlatformTeleporter) y el
/// siguiente es su destino, no se dibujan flechas entre ellos (el jugador "salta").
/// </summary>
public class GuiaCamino : MonoBehaviour
{
    public Material materialFlechas;
    public Material materialFaro;

    [Tooltip("Metros (del mundo) entre flechas.")]
    public float separacion = 3f;

    [Tooltip("Tamaño de cada flecha (m del mundo).")]
    public float tamano = 0.9f;

    [Tooltip("No dibujar flechas en los primeros metros (para no tapar al jugador).")]
    public float distanciaInicio = 2.5f;

    public float tamanoFaro = 1.6f;
    public float grosorHaz = 0.12f;

    private readonly List<Transform> flechas = new List<Transform>();
    private Transform contenedor;
    private Transform faro;
    private Transform faroFlecha;
    private Transform faroHaz;
    private Vector3 faroBase;
    private Mesh malla;

    private struct PuntoCamino
    {
        public Vector3 pos;
        public bool saltoDesdeAnterior;
    }

    private void Awake()
    {
        malla = UtilRecorrido.MallaFlecha();
        contenedor = new GameObject("Flechas del camino").transform;
        contenedor.SetParent(transform, false);
        CrearFaro();
    }

    /// <summary>Muestra flechas desde 'desde' hasta la estación (pasando por sus puntos de camino) y el faro.</summary>
    public void Mostrar(Vector3 desde, Estacion hacia)
    {
        OcultarFlechas();

        var puntos = new List<PuntoCamino> { new PuntoCamino { pos = desde } };
        VRPlatformTeleporter teleAnterior = null;
        if (hacia.caminoDesdeAnterior != null)
        {
            foreach (Transform t in hacia.caminoDesdeAnterior)
            {
                if (t == null) continue;
                bool salto = teleAnterior != null && teleAnterior.destinationPoint == t;
                puntos.Add(new PuntoCamino { pos = t.position, saltoDesdeAnterior = salto });
                teleAnterior = t.GetComponent<VRPlatformTeleporter>();
            }
        }
        puntos.Add(new PuntoCamino { pos = hacia.transform.position });

        // Largo total (sin contar saltos) para saber dónde terminar.
        float largoTotal = 0f;
        for (int i = 1; i < puntos.Count; i++)
            if (!puntos[i].saltoDesdeAnterior) largoTotal += UtilRecorrido.DistanciaPlana(puntos[i - 1].pos, puntos[i].pos);
        float fin = largoTotal - hacia.radioLlegada * 0.7f;

        float recorrido = 0f;
        float siguiente = distanciaInicio;
        for (int i = 1; i < puntos.Count; i++)
        {
            if (puntos[i].saltoDesdeAnterior)
            {
                siguiente = recorrido + separacion * 0.5f; // reanudar poco después del destino
                continue;
            }

            Vector3 a = puntos[i - 1].pos;
            Vector3 b = puntos[i].pos;
            float largo = UtilRecorrido.DistanciaPlana(a, b);
            if (largo < 0.01f) continue;
            Vector3 dir = new Vector3(b.x - a.x, 0f, b.z - a.z) / largo;

            while (siguiente <= recorrido + largo && siguiente <= fin)
            {
                Vector3 p = a + dir * (siguiente - recorrido);
                p.y = UtilRecorrido.Suelo(p) + 0.06f * tamano;
                Transform f = UtilRecorrido.CrearFlecha("Flecha", contenedor, materialFlechas, malla).transform;
                f.SetPositionAndRotation(p, Quaternion.LookRotation(dir));
                f.localScale = Vector3.one * tamano;
                flechas.Add(f);
                siguiente += separacion;
            }
            recorrido += largo;
        }

        MostrarFaro(hacia);
    }

    public void MostrarFaro(Estacion e)
    {
        Vector3 p = e.transform.position;
        faroBase = new Vector3(p.x, p.y + e.alturaFaro, p.z);
        faro.position = faroBase;
        faroHaz.localScale = new Vector3(grosorHaz, e.alturaFaro * 0.5f, grosorHaz);
        faroHaz.localPosition = new Vector3(0f, -e.alturaFaro * 0.5f, 0f);
        faroFlecha.localScale = Vector3.one * tamanoFaro;
        faro.gameObject.SetActive(true);
    }

    public void OcultarFlechas()
    {
        foreach (Transform f in flechas)
            if (f != null) Destroy(f.gameObject);
        flechas.Clear();
    }

    public void Ocultar()
    {
        OcultarFlechas();
        faro.gameObject.SetActive(false);
    }

    private void Update()
    {
        float t = Time.time;
        for (int i = 0; i < flechas.Count; i++)
        {
            // Onda que avanza hacia la estación.
            float s = tamano * (1f + 0.25f * Mathf.Max(0f, Mathf.Sin(t * 4f - i * 0.7f)));
            flechas[i].localScale = new Vector3(s, tamano, s);
        }

        if (faro.gameObject.activeSelf)
        {
            faro.position = faroBase + Vector3.up * (Mathf.Sin(t * 2f) * 0.15f * tamanoFaro);
            faroFlecha.localRotation = Quaternion.Euler(0f, t * 90f, 0f) * Quaternion.Euler(90f, 0f, 0f);
        }
    }

    private void CrearFaro()
    {
        faro = new GameObject("Faro").transform;
        faro.SetParent(transform, false);

        faroFlecha = UtilRecorrido.CrearFlecha("Flecha", faro, materialFaro, malla).transform;

        GameObject haz = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        haz.name = "Haz";
        Destroy(haz.GetComponent<Collider>());
        haz.transform.SetParent(faro, false);
        Renderer r = haz.GetComponent<Renderer>();
        r.sharedMaterial = materialFaro;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        faroHaz = haz.transform;

        faro.gameObject.SetActive(false);
    }
}
