using System.Collections;
using System.Collections.Generic;
using Unity.XR.CoreUtils;
using UnityEngine;

/// <summary>
/// Estación 8 · Viaje en el eco-bus (autobús de energía renovable).
/// Cuando el jugador se para en la plataforma de la parada: el autobús toca su timbre, el jugador
/// "sube" (se desliza hasta su asiento), el autobús recorre la ruta de regreso mientras Axo explica
/// los beneficios del transporte público con energía renovable, y al llegar el jugador baja frente
/// a la mesa de bienvenida y se completa la estación (aparece el certificado).
/// Durante el viaje se desactiva el movimiento del jugador (caminar, teletransporte y gravedad).
/// </summary>
public class ViajeEcoBus : MonoBehaviour
{
    [Header("Referencias")]
    public Estacion estacion;

    [Tooltip("Raíz del autobús (escala 1). El modelo va como hijo.")]
    public Transform bus;

    [Tooltip("Plataforma de la parada: al pararse en ella empieza el viaje.")]
    public BoxCollider plataforma;

    [Tooltip("Punto dentro del autobús (en el piso) donde va el jugador durante el viaje. Hijo del autobús.")]
    public Transform asiento;

    [Tooltip("Punto donde baja el jugador al llegar (frente a la mesa de bienvenida).")]
    public Transform puntoBajada;

    [Tooltip("Ruta del autobús desde la parada hasta la llegada (incluye ambos extremos).")]
    public Transform[] ruta;

    [Header("Voz de Axo")]
    [Tooltip("Líneas del guion (sección 'generales') que Axo dice durante el viaje.")]
    public string[] lineasViaje = { "bus_viaje_0", "bus_viaje_1", "bus_viaje_2", "bus_viaje_3", "bus_viaje_4", "bus_viaje_5" };

    [Header("Animación")]
    public float duracionSubida = 2.5f;
    public float duracionBajada = 2f;
    [Tooltip("Duración mínima del trayecto (s). Si Axo habla más, el autobús va más despacio para llegar justo al terminar.")]
    public float duracionMinimaViaje = 20f;
    [Tooltip("Velocidad máxima (m del mundo por segundo).")]
    public float velocidadMaxima = 40f;
    public float velocidadGiro = 3f;

    [Header("Sonidos (opcionales)")]
    public AudioSource timbre;
    public AudioSource motor;

    public bool EnViaje { get; private set; }

    private const string NombreJugadorEscritorio = "JugadorAjolote";

    private bool iniciado;
    private readonly List<Behaviour> desactivados = new List<Behaviour>();
    private CharacterController ccDesactivado;

    private void Update()
    {
        if (iniciado || estacion == null || plataforma == null) return;
        if (estacion.Estado != EstadoEstacion.Activa) return;
        if (!UtilRecorrido.PosicionJugador(out Vector3 p)) return;

        Bounds b = plataforma.bounds;
        if (p.x >= b.min.x && p.x <= b.max.x && p.z >= b.min.z && p.z <= b.max.z)
            Iniciar();
    }

    /// <summary>Empieza el viaje (también se puede llamar desde un evento o botón de depuración).</summary>
    public void Iniciar()
    {
        if (iniciado) return;
        Transform jugador = BuscarJugador();
        if (jugador == null || bus == null || asiento == null)
        {
            Debug.LogWarning("[Eco-bus] Falta el jugador, el autobús o el asiento; se completa la estación sin viaje.");
            estacion?.Completar();
            iniciado = true;
            return;
        }
        iniciado = true;
        StartCoroutine(Viaje(jugador));
    }

    private IEnumerator Viaje(Transform jugador)
    {
        EnViaje = true;
        EsquivarVehiculos.Registrar(bus); // los NPCs se apartan a su paso
        estacion.NotificarProgreso();
        HUDAxo.Instancia?.QuitarObjetivo();
        if (timbre != null) timbre.Play();

        BloquearJugador(jugador);

        // 1. Subir al autobús.
        yield return Deslizar(jugador, asiento, duracionSubida);
        Transform padreOriginal = jugador.parent;
        jugador.SetParent(bus, true);

        // 2. Axo explica mientras el autobús avanza.
        NarradorAxo n = NarradorAxo.Instancia;
        n?.Decir(lineasViaje, true);
        yield return new WaitForSeconds(0.8f);
        if (motor != null) motor.Play();

        List<Vector3> puntos = RutaSuave();
        float largo = Largo(puntos);
        float duracion = Mathf.Max(duracionMinimaViaje, DuracionNarracion() + 1.5f, largo / velocidadMaxima);
        yield return Recorrer(puntos, largo, duracion);

        if (motor != null) motor.Stop();
        while (n != null && n.Hablando) yield return null;
        if (timbre != null) timbre.Play();
        yield return new WaitForSeconds(0.6f);

        // 3. Bajar frente a la mesa de bienvenida.
        jugador.SetParent(padreOriginal, true);
        if (puntoBajada != null) yield return Deslizar(jugador, puntoBajada, duracionBajada);
        // Que el jugador quede derecho (sin inclinación heredada del autobús).
        jugador.rotation = Quaternion.Euler(0f, jugador.eulerAngles.y, 0f);

        DesbloquearJugador();
        EsquivarVehiculos.Quitar(bus);
        EnViaje = false;
        estacion.Completar();
    }

    // ------------------------------------------------------------------
    // Movimiento del autobús
    // ------------------------------------------------------------------

    private IEnumerator Recorrer(List<Vector3> puntos, float largo, float duracion)
    {
        if (puntos.Count < 2 || largo < 0.01f) yield break;
        int tramo = 0;
        float recorrido = 0f;
        for (float t = 0f; t < duracion; t += Time.deltaTime)
        {
            float k = t / duracion;
            float s = largo * k * k * (3f - 2f * k); // arranca y frena suavemente
            Vector3 pos = PuntoEn(puntos, s, ref tramo, ref recorrido);
            int tramoAdelante = tramo;
            float recorridoAdelante = recorrido;
            Vector3 adelante = PuntoEn(puntos, Mathf.Min(largo, s + 6f * 5f), ref tramoAdelante, ref recorridoAdelante);

            bus.position = pos;
            Vector3 dir = adelante - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.01f)
                bus.rotation = Quaternion.Slerp(bus.rotation, Quaternion.LookRotation(dir), velocidadGiro * Time.deltaTime);
            yield return null;
        }
        bus.position = puntos[puntos.Count - 1];
    }

    /// <summary>Punto a la distancia s de la polilínea (avanza los índices, que solo crecen).</summary>
    private static Vector3 PuntoEn(List<Vector3> p, float s, ref int tramo, ref float acumulado)
    {
        while (tramo < p.Count - 2)
        {
            float l = Vector3.Distance(p[tramo], p[tramo + 1]);
            if (acumulado + l >= s) break;
            acumulado += l;
            tramo++;
        }
        float lt = Vector3.Distance(p[tramo], p[tramo + 1]);
        return lt < 0.0001f ? p[tramo + 1] : Vector3.Lerp(p[tramo], p[tramo + 1], Mathf.Clamp01((s - acumulado) / lt));
    }

    private static float Largo(List<Vector3> p)
    {
        float l = 0f;
        for (int i = 1; i < p.Count; i++) l += Vector3.Distance(p[i - 1], p[i]);
        return l;
    }

    /// <summary>Ruta con curvas suaves (Catmull-Rom), empezando donde está el autobús.</summary>
    private List<Vector3> RutaSuave()
    {
        var control = new List<Vector3> { bus.position };
        if (ruta != null)
            foreach (Transform t in ruta)
                if (t != null && Vector3.Distance(t.position, control[control.Count - 1]) > 0.5f) control.Add(t.position);

        var salida = new List<Vector3>();
        if (control.Count < 2) return control;
        for (int i = 0; i < control.Count - 1; i++)
        {
            Vector3 p0 = control[Mathf.Max(i - 1, 0)], p1 = control[i], p2 = control[i + 1],
                p3 = control[Mathf.Min(i + 2, control.Count - 1)];
            int pasos = Mathf.Clamp(Mathf.CeilToInt(Vector3.Distance(p1, p2) / 10f), 2, 40);
            for (int j = 0; j < pasos; j++)
            {
                float t = j / (float)pasos;
                Vector3 q = 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t +
                                    (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
                q.y = Mathf.Lerp(p1.y, p2.y, t); // sin "brincos" verticales
                salida.Add(q);
            }
        }
        salida.Add(control[control.Count - 1]);
        return salida;
    }

    private float DuracionNarracion()
    {
        NarradorAxo n = NarradorAxo.Instancia;
        float tono = n != null ? n.tono : 1f;
        float pausa = n != null ? n.pausaEntreLineas : 0.4f;
        float cps = n != null ? n.caracteresPorSegundo : 15f;
        float total = 0f;
        foreach (string id in lineasViaje)
        {
            string texto = GuionAxo.Texto(id);
            if (texto == null) continue;
            AudioClip c = GuionAxo.Clip(id);
            total += (c != null ? c.length / Mathf.Max(0.1f, tono) : Mathf.Max(2.5f, texto.Length / cps)) + pausa + 0.15f;
        }
        return total;
    }

    // ------------------------------------------------------------------
    // Jugador
    // ------------------------------------------------------------------

    private static Transform BuscarJugador()
    {
        XROrigin xr = FindAnyObjectByType<XROrigin>();
        if (xr != null && xr.isActiveAndEnabled) return xr.transform;
        // Jugador de escritorio (JugadorAjolote está en otro ensamblado: se busca por su CharacterController).
        foreach (CharacterController cc in FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
            if (cc.enabled && cc.gameObject.activeInHierarchy &&cc.GetComponent(NombreJugadorEscritorio) != null) return cc.transform;
        return null;
    }

    /// <summary>Mueve al jugador (con giro suave) hasta que su cabeza quede sobre el destino, mirando hacia su frente.</summary>
    private IEnumerator Deslizar(Transform jugador, Transform destino, float duracion)
    {
        XROrigin xr = jugador.GetComponent<XROrigin>();
        Transform cabeza = xr != null && xr.Camera != null ? xr.Camera.transform : null;

        Vector3 inicioCabeza = cabeza != null ? cabeza.position : jugador.position;
        float yawInicio = cabeza != null ? cabeza.eulerAngles.y : jugador.eulerAngles.y;
        float yInicio = jugador.position.y;

        for (float t = 0f; t <= duracion; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / duracion));
            float yawDestino = destino.eulerAngles.y;
            Vector3 objetivo = destino.position; // el destino puede moverse (asiento dentro del autobús)
            Vector3 cabezaH = Vector3.Lerp(new Vector3(inicioCabeza.x, 0f, inicioCabeza.z),
                new Vector3(objetivo.x, 0f, objetivo.z), k);
            float yaw = Mathf.LerpAngle(yawInicio, yawDestino, k);
            float y = Mathf.Lerp(yInicio, objetivo.y, k);
            Colocar(jugador, cabeza, cabezaH, yaw, y);
            yield return null;
        }
        Colocar(jugador, cabeza, new Vector3(destino.position.x, 0f, destino.position.z), destino.eulerAngles.y,
            destino.position.y);
    }

    /// <summary>Gira al jugador para que la cabeza mire a 'yaw' y lo mueve para que la cabeza quede en (x, z) y sus pies en y.</summary>
    private static void Colocar(Transform jugador, Transform cabeza, Vector3 cabezaH, float yaw, float y)
    {
        if (cabeza == null)
        {
            jugador.SetPositionAndRotation(new Vector3(cabezaH.x, y, cabezaH.z), Quaternion.Euler(0f, yaw, 0f));
            return;
        }
        float giro = Mathf.DeltaAngle(cabeza.eulerAngles.y, yaw);
        jugador.RotateAround(cabeza.position, Vector3.up, giro);
        Vector3 c = cabeza.position;
        jugador.position += new Vector3(cabezaH.x - c.x, y - jugador.position.y, cabezaH.z - c.z);
    }

    private void BloquearJugador(Transform jugador)
    {
        desactivados.Clear();
        foreach (Behaviour b in jugador.GetComponentsInChildren<Behaviour>())
        {
            if (!b.enabled) continue;
            // Proveedores de locomoción de XRI (caminar, girar, teletransporte, gravedad) y el jugador de escritorio.
            bool bloquear = b is UnityEngine.XR.Interaction.Toolkit.Locomotion.LocomotionProvider ||
                            b.GetType().Name == NombreJugadorEscritorio ||
                            b.GetType().Name == "GravityProvider";
            if (!bloquear) continue;
            b.enabled = false;
            desactivados.Add(b);
        }
        ccDesactivado = jugador.GetComponent<CharacterController>();
        if (ccDesactivado != null && ccDesactivado.enabled) ccDesactivado.enabled = false;
        else ccDesactivado = null;
    }

    private void DesbloquearJugador()
    {
        if (ccDesactivado != null) ccDesactivado.enabled = true;
        foreach (Behaviour b in desactivados)
            if (b != null) b.enabled = true;
        desactivados.Clear();
        ccDesactivado = null;
    }

    private void OnDrawGizmos()
    {
        if (ruta == null) return;
        Gizmos.color = new Color(0.2f, 1f, 0.4f);
        Vector3? prev = bus != null ? bus.position : (Vector3?)null;
        foreach (Transform t in ruta)
        {
            if (t == null) continue;
            if (prev.HasValue) Gizmos.DrawLine(prev.Value + Vector3.up, t.position + Vector3.up);
            Gizmos.DrawWireSphere(t.position + Vector3.up, 2f);
            prev = t.position;
        }
    }
}
