using UnityEngine;

/// <summary>
/// Cuando el jugador pasa cerca de una casa con paneles solares (mientras camina entre estaciones),
/// Axo comenta los beneficios de la energía renovable. Lo dice una sola vez por partida y espera
/// a que Axo no esté hablando ni el jugador esté haciendo una actividad, para no interrumpir.
/// Lo crea el menú "Vecindario VR > 6. Poner paneles solares en casas".
/// </summary>
public class AvisoPanelesSolares : MonoBehaviour
{
    [Tooltip("Centro de cada grupo de paneles (uno por casa).")]
    public Transform[] paneles;

    [Tooltip("Distancia horizontal (m del mundo) a la que Axo hace el comentario.")]
    public float radio = 60f;

    [Tooltip("Líneas del guion (sección 'generales') que dice Axo.")]
    public string[] lineas = { "solar_0", "solar_1", "solar_2", "solar_3" };

    private bool dicho;
    private float siguienteRevision;

    private void Update()
    {
        if (dicho || Time.time < siguienteRevision) return;
        siguienteRevision = Time.time + 0.25f;

        // Sólo durante el recorrido, ya terminada la bienvenida, y sin interrumpir nada.
        GestorRecorrido gestor = GestorRecorrido.Instancia;
        NarradorAxo narrador = NarradorAxo.Instancia;
        if (gestor == null || narrador == null || gestor.Terminado || gestor.Indice < 1) return;
        if (narrador.Hablando) return;
        Estacion actual = gestor.Actual;
        if (actual != null && actual.JugadorDentro) return;
        foreach (ViajeEcoBus viaje in FindObjectsByType<ViajeEcoBus>(FindObjectsSortMode.None))
            if (viaje.EnViaje) return;

        if (!UtilRecorrido.PosicionJugador(out Vector3 jugador) || !HayPanelCerca(jugador)) return;

        dicho = true;
        narrador.Decir(lineas);
    }

    private bool HayPanelCerca(Vector3 jugador)
    {
        if (paneles == null) return false;
        foreach (Transform p in paneles)
            if (p != null && UtilRecorrido.DistanciaPlana(jugador, p.position) <= radio) return true;
        return false;
    }

    private void OnDrawGizmosSelected()
    {
        if (paneles == null) return;
        Gizmos.color = new Color(1f, 0.85f, 0.1f, 0.6f);
        foreach (Transform p in paneles)
            if (p != null) Gizmos.DrawWireSphere(p.position, radio);
    }
}
