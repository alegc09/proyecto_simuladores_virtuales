using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Controla el recorrido ecológico: activa las estaciones en orden, guía al jugador con
/// flechas y faro, lleva los puntos, hace que Axo dé consejos mientras caminas y muestra
/// el certificado final.
/// Tecla F2 (solo en el editor): completa la estación actual, para probar el recorrido.
/// </summary>
[RequireComponent(typeof(GuiaCamino))]
public class GestorRecorrido : MonoBehaviour
{
    public static GestorRecorrido Instancia { get; private set; }

    [Tooltip("Estaciones en orden. Si se deja vacía, se buscan en la escena y se ordenan por número.")]
    public List<Estacion> estaciones = new List<Estacion>();

    [Tooltip("Segundos de silencio, mientras caminas entre estaciones, antes de que Axo diga un consejo.")]
    public float segundosEntreConsejos = 25f;

    [Tooltip("Espera al iniciar la escena antes de que Axo empiece a hablar.")]
    public float esperaInicial = 1.5f;

    public int Indice { get; private set; } = -1;
    public int Puntos { get; private set; }
    public bool Terminado { get; private set; }

    public Estacion Actual => Indice >= 0 && Indice < estaciones.Count ? estaciones[Indice] : null;

    private GuiaCamino guia;
    private int siguienteConsejo;
    private float ultimoConsejo;

    private void Awake()
    {
        Instancia = this;
        guia = GetComponent<GuiaCamino>();

        if (estaciones.Count == 0)
            estaciones.AddRange(FindObjectsByType<Estacion>(FindObjectsSortMode.None));
        estaciones.RemoveAll(e => e == null || !e.gameObject.activeInHierarchy);
        estaciones.Sort((a, b) => a.numero.CompareTo(b.numero));
    }

    private void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
    }

    private IEnumerator Start()
    {
        ActualizarHUD();
        yield return new WaitForSeconds(esperaInicial);
        if (estaciones.Count > 0) Activar(0);
    }

    private void Activar(int i)
    {
        Indice = i;
        Estacion e = Actual;
        HUDAxo.Instancia?.MostrarEstado("");

        NarradorAxo.Instancia?.Decir(GuionAxo.Ids(e.numero, "llamado"));
        e.Activar();

        if (!e.JugadorDentro)
        {
            Vector3 desde = i > 0 ? estaciones[i - 1].transform.position
                : (UtilRecorrido.PosicionJugador(out Vector3 p) ? p : e.transform.position);
            guia.Mostrar(desde, e);
        }
        else
        {
            guia.MostrarFaro(e);
        }

        HUDAxo.Instancia?.FijarObjetivo(e.transform.position, e.radioLlegada);
        ActualizarHUD();
    }

    public void JugadorLlego(Estacion e)
    {
        if (e == Actual) guia.OcultarFlechas();
    }

    public void EstacionCompletada(Estacion e)
    {
        if (e != Actual) return;
        Puntos += e.puntos;
        guia.Ocultar();
        HUDAxo.Instancia?.QuitarObjetivo();
        ActualizarHUD();
        StartCoroutine(SiguienteCuandoAxoTermine());
    }

    private IEnumerator SiguienteCuandoAxoTermine()
    {
        yield return null;
        while (NarradorAxo.Instancia != null && NarradorAxo.Instancia.Hablando) yield return null;
        yield return new WaitForSeconds(0.5f);

        if (Indice + 1 < estaciones.Count) Activar(Indice + 1);
        else Final();
    }

    private void Final()
    {
        Terminado = true;
        Indice = estaciones.Count;
        HUDAxo.Instancia?.QuitarObjetivo();
        NarradorAxo.Instancia?.Decir(new[] { "gen_final_1", "gen_final_2" });
        HUDAxo.Instancia?.MostrarFinal(
            "<size=50><b>¡Felicidades!</b></size>\n" +
            "<size=40>Ciudadano Ecológico</size>\n\n" +
            $"Estaciones completadas: {estaciones.Count} de {estaciones.Count}\n" +
            $"Puntos: {Puntos}\n\n" +
            "<size=26>Gracias por cuidar el Vecindario Ecológico</size>");
        ActualizarHUD();
    }

    private void Update()
    {
        DarConsejoSiToca();

#if UNITY_EDITOR
        if (Input.GetKeyDown(KeyCode.F2)) ForzarCompletarActual();
#endif
    }

    private void DarConsejoSiToca()
    {
        NarradorAxo n = NarradorAxo.Instancia;
        Estacion e = Actual;
        if (Terminado || n == null || e == null || e.JugadorDentro || n.Hablando) return;
        if (GuionAxo.CantidadConsejos == 0) return;

        float silencio = Time.time - Mathf.Max(n.UltimaVezQueHablo, ultimoConsejo);
        if (silencio < segundosEntreConsejos) return;

        n.Decir("consejo_" + (siguienteConsejo % GuionAxo.CantidadConsejos));
        siguienteConsejo++;
        ultimoConsejo = Time.time;
    }

    /// <summary>Completa la estación actual (para pruebas o para botones de depuración).</summary>
    public void ForzarCompletarActual()
    {
        Estacion e = Actual;
        if (e != null && e.Estado == EstadoEstacion.Activa) e.Completar();
    }

    private void ActualizarHUD()
    {
        if (HUDAxo.Instancia == null) return;
        int ultimo = estaciones.Count > 0 ? estaciones[estaciones.Count - 1].numero : 0;
        string linea;
        if (Terminado) linea = "Recorrido completado";
        else if (Actual == null) linea = "Vecindario Ecológico";
        else if (Actual.numero == 0) linea = "Bienvenida";
        else linea = $"Estación {Actual.numero} de {ultimo}: {Actual.Titulo}";
        HUDAxo.Instancia.MostrarProgreso($"<b>{linea}</b>\nPuntos: {Puntos}");
    }
}
