using UnityEngine;
using UnityEngine.Events;

public enum EstadoEstacion { Bloqueada, Activa, Completada }

/// <summary>
/// Una estación del recorrido ecológico. Detecta cuando llega el jugador, hace que Axo
/// explique la actividad, da pistas si el jugador se atora y avisa al GestorRecorrido
/// cuando la actividad se completa (llamando a <see cref="Completar"/>).
/// Los textos y audios salen del guion (Resources/Axo/guion.json) según <see cref="numero"/>.
/// </summary>
public class Estacion : MonoBehaviour
{
    [Tooltip("Número de la estación en el guion (0 = Bienvenida).")]
    public int numero;

    [Tooltip("Radio (m) alrededor de la estación en el que se considera que el jugador llegó.")]
    public float radioLlegada = 6f;

    [Tooltip("Puntos que se ganan al completarla.")]
    public int puntos = 100;

    [Tooltip("Segundos sin progreso (y sin que Axo hable) antes de dar una pista.")]
    public float segundosParaPista = 20f;

    [Tooltip("Puntos intermedios del camino desde la estación anterior (opcional). Las flechas pasarán por ellos.")]
    public Transform[] caminoDesdeAnterior;

    [Tooltip("Altura del marcador flotante sobre la estación.")]
    public float alturaFaro = 4.5f;

    public UnityEvent alActivarse = new UnityEvent();
    public UnityEvent alLlegarJugador = new UnityEvent();
    public UnityEvent alCompletarse = new UnityEvent();

    public EstadoEstacion Estado { get; private set; } = EstadoEstacion.Bloqueada;
    public bool JugadorDentro { get; private set; }

    public string Titulo
    {
        get
        {
            EstacionGuion e = GuionAxo.Estacion(numero);
            return e != null ? e.titulo : name;
        }
    }

    private bool introDicha;
    private float ultimoProgreso;
    private int indicePista;

    public void Activar()
    {
        if (Estado != EstadoEstacion.Bloqueada) return;
        Estado = EstadoEstacion.Activa;
        introDicha = false;
        indicePista = 0;
        alActivarse.Invoke();

        // Si el jugador ya está aquí (por ejemplo, la Bienvenida), empieza de inmediato.
        if (JugadorDentro) AlEntrar();
    }

    /// <summary>Las actividades lo llaman cuando el jugador hace algo útil (reinicia el tiempo de pistas).</summary>
    public void NotificarProgreso() => ultimoProgreso = Time.time;

    /// <summary>Marca la actividad como completada. Se puede conectar desde eventos del Inspector.</summary>
    public void Completar()
    {
        if (Estado == EstadoEstacion.Completada) return;
        if (Estado == EstadoEstacion.Bloqueada)
        {
            Narrador()?.Decir("gen_aun_no", true);
            return;
        }

        Estado = EstadoEstacion.Completada;
        Narrador()?.Decir(GuionAxo.Ids(numero, "exito"), true);
        alCompletarse.Invoke();
        if (GestorRecorrido.Instancia != null) GestorRecorrido.Instancia.EstacionCompletada(this);
    }

    private void Update()
    {
        if (!UtilRecorrido.PosicionJugador(out Vector3 p)) return;

        bool dentro = UtilRecorrido.DistanciaPlana(p, transform.position) <= radioLlegada;
        if (dentro && !JugadorDentro)
        {
            JugadorDentro = true;
            AlEntrar();
        }
        JugadorDentro = dentro;

        if (Estado != EstadoEstacion.Activa || !introDicha) return;

        NarradorAxo n = Narrador();
        if (n != null && n.Hablando)
        {
            ultimoProgreso = Time.time; // el tiempo de pistas cuenta desde que Axo se calla
            return;
        }

        if (JugadorDentro && Time.time - ultimoProgreso > segundosParaPista)
        {
            var pistas = GuionAxo.Ids(numero, "pista");
            if (pistas.Count > 0 && n != null)
            {
                n.Decir(pistas[indicePista % pistas.Count]);
                indicePista++;
            }
            ultimoProgreso = Time.time;
        }
    }

    private void AlEntrar()
    {
        if (Estado != EstadoEstacion.Activa || introDicha) return;
        introDicha = true;
        ultimoProgreso = Time.time;
        Narrador()?.Decir(GuionAxo.Ids(numero, "intro"));
        alLlegarJugador.Invoke();
        if (GestorRecorrido.Instancia != null) GestorRecorrido.Instancia.JugadorLlego(this);
    }

    private static NarradorAxo Narrador() => NarradorAxo.Instancia;

    private void OnDrawGizmos()
    {
        Gizmos.color = Estado == EstadoEstacion.Completada ? Color.green :
                       Estado == EstadoEstacion.Activa ? Color.yellow : new Color(1f, 1f, 1f, 0.4f);
        Gizmos.DrawWireSphere(transform.position, radioLlegada);
    }
}
