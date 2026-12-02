using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Interfaz que acompaña la vista del jugador: subtítulos de Axo, progreso del recorrido,
/// brújula hacia la siguiente estación y certificado final.
/// Se construye en tiempo de ejecución y se pega a la cámara principal (sirve en VR y en escritorio).
/// </summary>
public class HUDAxo : MonoBehaviour
{
    public static HUDAxo Instancia { get; private set; }

    [Tooltip("Distancia del panel frente a los ojos (metros).")]
    public float distancia = 1.1f;

    [Tooltip("Material de la flecha de la brújula.")]
    public Material materialBrujula;

    private Camera camaraActual;
    private Transform raiz;
    private GameObject panelSubtitulo;
    private TextMeshProUGUI textoSubtitulo;
    private TextMeshProUGUI textoProgreso;
    private GameObject panelEstado;
    private TextMeshProUGUI textoEstado;
    private TextMeshProUGUI textoDistancia;
    private Transform brujula;
    private GameObject panelFinal;
    private TextMeshProUGUI textoFinal;

    private bool hayObjetivo;
    private Vector3 objetivo;
    private float radioObjetivo;

    private void Awake()
    {
        Instancia = this;
        Construir();
    }

    private void OnDestroy()
    {
        if (Instancia == this) Instancia = null;
    }

    // ------------------------------------------------------------------ API

    public void MostrarSubtitulo(string texto)
    {
        textoSubtitulo.text = "<color=#FFB347><b>Axo:</b></color> " + texto;
        panelSubtitulo.SetActive(true);
    }

    public void OcultarSubtitulo() => panelSubtitulo.SetActive(false);

    public void MostrarProgreso(string texto) => textoProgreso.text = texto;

    /// <summary>Línea de estado de la actividad (contador, tiempo...). Texto vacío la oculta.</summary>
    public void MostrarEstado(string texto)
    {
        bool hay = !string.IsNullOrEmpty(texto);
        if (hay && textoEstado.text != texto) textoEstado.text = texto;
        if (panelEstado.activeSelf != hay) panelEstado.SetActive(hay);
    }

    public void FijarObjetivo(Vector3 posicion, float radio)
    {
        hayObjetivo = true;
        objetivo = posicion;
        radioObjetivo = radio;
    }

    public void QuitarObjetivo() => hayObjetivo = false;

    public void MostrarFinal(string texto)
    {
        textoFinal.text = texto;
        panelFinal.SetActive(true);
    }

    // ------------------------------------------------------------------ Ciclo

    private void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != camaraActual)
        {
            camaraActual = cam;
            if (cam != null)
            {
                raiz.SetParent(cam.transform, false);
                raiz.localPosition = new Vector3(0f, 0f, distancia);
                raiz.localRotation = Quaternion.identity;
            }
        }
        raiz.gameObject.SetActive(camaraActual != null);
        if (camaraActual != null) ActualizarBrujula();
    }

    private void ActualizarBrujula()
    {
        Vector3 cam = camaraActual.transform.position;
        float dist = hayObjetivo ? UtilRecorrido.DistanciaPlana(cam, objetivo) : 0f;
        bool visible = hayObjetivo && dist > radioObjetivo;

        brujula.gameObject.SetActive(visible);
        textoDistancia.gameObject.SetActive(visible);
        if (!visible) return;

        Vector3 dir = objetivo - cam;
        dir.y = 0f;
        Vector3 local = camaraActual.transform.InverseTransformDirection(dir);
        float angulo = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
        // Gira la flecha en su plano y luego inclina el plano hacia los ojos.
        brujula.localRotation = Quaternion.Euler(-60f, 0f, 0f) * Quaternion.Euler(0f, angulo, 0f);
        textoDistancia.text = $"Siguiente estación: {Mathf.RoundToInt(dist)} m";
    }

    // ------------------------------------------------------------------ Construcción

    private void Construir()
    {
        raiz = new GameObject("HUD Axo (vista)").transform;
        raiz.SetParent(transform, false);

        var lienzoGO = new GameObject("Lienzo", typeof(RectTransform), typeof(Canvas));
        lienzoGO.transform.SetParent(raiz, false);
        var lienzo = lienzoGO.GetComponent<Canvas>();
        lienzo.renderMode = RenderMode.WorldSpace;
        lienzo.sortingOrder = 100;
        var rt = (RectTransform)lienzoGO.transform;
        rt.sizeDelta = new Vector2(1000f, 600f);
        rt.localScale = Vector3.one * 0.001f; // 1000 px = 1 m

        // Subtítulos (abajo)
        panelSubtitulo = Panel(rt, "Subtitulos", new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(900f, 150f),
            new Color(0f, 0f, 0f, 0.7f));
        textoSubtitulo = Texto(panelSubtitulo.transform, 32f, TextAlignmentOptions.MidlineLeft, new Vector2(24f, 12f));
        panelSubtitulo.SetActive(false);

        // Progreso (arriba a la izquierda)
        GameObject panelProgreso = Panel(rt, "Progreso", new Vector2(0f, 1f), new Vector2(20f, -20f), new Vector2(520f, 90f),
            new Color(0.05f, 0.25f, 0.1f, 0.7f));
        textoProgreso = Texto(panelProgreso.transform, 26f, TextAlignmentOptions.MidlineLeft, new Vector2(16f, 8f));

        // Estado de la actividad (debajo del progreso)
        panelEstado = Panel(rt, "Estado", new Vector2(0f, 1f), new Vector2(20f, -118f), new Vector2(620f, 56f),
            new Color(0.35f, 0.22f, 0.02f, 0.75f));
        textoEstado = Texto(panelEstado.transform, 24f, TextAlignmentOptions.MidlineLeft, new Vector2(16f, 6f));
        panelEstado.SetActive(false);

        // Distancia a la siguiente estación (arriba al centro)
        GameObject panelDist = Panel(rt, "Distancia", new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(380f, 50f),
            new Color(0f, 0f, 0f, 0f));
        textoDistancia = Texto(panelDist.transform, 26f, TextAlignmentOptions.Center, Vector2.zero);
        textoDistancia.fontStyle = FontStyles.Bold;

        // Brújula 3D (flecha) arriba al centro
        if (materialBrujula == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            materialBrujula = new Material(sh != null ? sh : Shader.Find("Unlit/Color")) { color = new Color(1f, 0.8f, 0.1f) };
        }
        brujula = UtilRecorrido.CrearFlecha("Brujula", raiz, materialBrujula, UtilRecorrido.MallaFlecha()).transform;
        brujula.localPosition = new Vector3(0f, 0.2f, 0f);
        brujula.localScale = Vector3.one * 0.09f;

        // Certificado final (centro)
        panelFinal = Panel(rt, "Final", new Vector2(0.5f, 0.5f), new Vector2(0f, 40f), new Vector2(760f, 330f),
            new Color(0.05f, 0.3f, 0.12f, 0.92f));
        textoFinal = Texto(panelFinal.transform, 34f, TextAlignmentOptions.Center, new Vector2(30f, 20f));
        panelFinal.SetActive(false);
    }

    private static GameObject Panel(RectTransform padre, string nombre, Vector2 ancla, Vector2 pos, Vector2 tam, Color color)
    {
        var go = new GameObject(nombre, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(padre, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = rt.pivot = ancla;
        rt.anchoredPosition = pos;
        rt.sizeDelta = tam;
        var img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    private static TextMeshProUGUI Texto(Transform padre, float tam, TextAlignmentOptions alineacion, Vector2 margen)
    {
        var go = new GameObject("Texto", typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(padre, false);
        var rt = (RectTransform)go.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = margen;
        rt.offsetMax = -margen;
        var t = go.GetComponent<TextMeshProUGUI>();
        t.fontSize = tam;
        t.alignment = alineacion;
        t.color = Color.white;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.raycastTarget = false;
        return t;
    }
}
