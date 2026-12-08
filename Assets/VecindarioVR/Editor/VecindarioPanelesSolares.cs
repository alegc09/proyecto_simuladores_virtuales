using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 6. Poner paneles solares en casas": coloca el modelo de panel solar
/// (Assets/solar-panel) sobre el techo de algunas casas, siguiendo la inclinación del techo,
/// y agrega <see cref="AvisoPanelesSolares"/> para que Axo hable de la energía renovable al pasar cerca.
///   • Si hay casas seleccionadas en Hierarchy, se usan esas.
///   • Si no, se usa una casa sí y una no (House1, House3, House5…).
/// Volver a ejecutarlo reemplaza los paneles anteriores.
/// </summary>
public static class VecindarioPanelesSolares
{
    internal const string NombreRaiz = "Paneles solares";
    private const string RutaModelo = "Assets/solar-panel/source/model.fbx";
    private const string CarpetaTexturas = "Assets/solar-panel/textures/";
    private const float K = S.Escala;

    /// <summary>Largo real de un panel (m humanos).</summary>
    private const float LargoPanel = 1.7f;

    /// <summary>Máximo de paneles por fila y de filas en cada techo.</summary>
    private const int MaxPorFila = 3, MaxFilas = 2;

    [MenuItem(S.Menu + "6. Poner paneles solares en casas", priority = 6)]
    public static void Poner()
    {
        GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaModelo);
        if (modelo == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                $"No encuentro el modelo del panel en '{RutaModelo}'. Espera a que Unity termine de importarlo e inténtalo de nuevo.",
                "OK");
            return;
        }

        List<Transform> casas = CasasElegidas(out bool porSeleccion);
        if (casas.Count == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR", "No encontré casas (House1, House2…) en la escena.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Poner paneles solares");
        int grupo = Undo.GetCurrentGroup();
        List<Transform> centros = PonerEnCasas(casas, modelo, out List<string> sinTecho);
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = S.BuscarPorNombre(NombreRaiz);

        bool hayVoces = GuionAxo.Clip("solar_0") != null;
        EditorUtility.DisplayDialog("Vecindario VR",
            $"Listo: paneles solares en {centros.Count} casa(s)" +
            (porSeleccion ? " (las seleccionadas)" : "") + ": " +
            string.Join(", ", centros.Select(c => c.name.Replace("Paneles ", ""))) + ".\n\n" +
            "Al pasar cerca de una de ellas durante el recorrido, Axo hablará de la energía renovable.\n" +
            (sinTecho.Count == 0 ? "" : "\nAVISO: no encontré un techo adecuado en: " + string.Join(", ", sinTecho) + ".\n") +
            (hayVoces ? "" : "\nAVISO: faltan los audios 'solar_*'. Usa 'Vecindario VR > Generar voces de Axo'.\n") +
            "\nSi quieres otras casas, selecciónalas en Hierarchy y vuelve a usar este menú.\nGuarda la escena (Ctrl+S).",
            "OK");
    }

    /// <summary>
    /// Vuelve a colocar los paneles en las mismas casas que ya los tenían (por ejemplo, después de cambiar
    /// el tamaño de las casas). Devuelve cuántas casas los tienen, o -1 si no había paneles.
    /// </summary>
    internal static int Reacomodar()
    {
        GameObject raizVieja = S.BuscarPorNombre(NombreRaiz);
        GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaModelo);
        if (raizVieja == null || modelo == null) return -1;

        var nombres = new HashSet<string>();
        foreach (Transform g in raizVieja.transform)
            if (g.name.StartsWith("Paneles ")) nombres.Add(g.name.Substring("Paneles ".Length));
        var casas = new List<Transform>();
        foreach (Transform t in S.TodosLosObjetos())
            if (t.gameObject.activeInHierarchy && S.EsCasa(t) && nombres.Contains(t.name)) casas.Add(t);
        if (casas.Count == 0) return -1;
        return PonerEnCasas(casas, modelo, out _).Count;
    }

    /// <summary>Reemplaza los paneles anteriores por paneles en 'casas'. Devuelve el centro de cada grupo creado.</summary>
    private static List<Transform> PonerEnCasas(List<Transform> casas, GameObject modelo, out List<string> sinTecho)
    {
        GameObject viejo = S.BuscarPorNombre(NombreRaiz);
        if (viejo != null) Undo.DestroyObjectImmediate(viejo);

        Material mat = MaterialPanel();
        Vector3 haciaSol = DireccionSol();

        GameObject raiz = new GameObject(NombreRaiz);
        Undo.RegisterCreatedObjectUndo(raiz, "Crear paneles solares");
        var centros = new List<Transform>();
        sinTecho = new List<string>();

        List<Collider> temporales = S.CollidersTemporales();
        try
        {
            foreach (Transform casa in casas)
            {
                Transform g = PonerEnCasa(casa, modelo, mat, haciaSol, raiz.transform);
                if (g != null) centros.Add(g);
                else sinTecho.Add(casa.name);
            }
        }
        finally
        {
            S.QuitarCollidersTemporales(temporales);
        }

        AvisoPanelesSolares aviso = raiz.AddComponent<AvisoPanelesSolares>();
        aviso.paneles = centros.ToArray();
        aviso.radio = 12f * K;
        return centros;
    }

    // ------------------------------------------------------------------

    private static List<Transform> CasasElegidas(out bool porSeleccion)
    {
        var todas = new List<Transform>();
        foreach (Transform t in S.TodosLosObjetos())
            if (t.gameObject.activeInHierarchy && S.EsCasa(t)) todas.Add(t);
        todas.Sort((a, b) => Numero(a).CompareTo(Numero(b)));

        // Casas seleccionadas (o que contienen algo seleccionado).
        var elegidas = new List<Transform>();
        foreach (Transform sel in Selection.transforms)
            foreach (Transform casa in todas)
                if ((sel == casa || sel.IsChildOf(casa)) && !elegidas.Contains(casa)) elegidas.Add(casa);

        porSeleccion = elegidas.Count > 0;
        if (porSeleccion) return elegidas;

        for (int i = 0; i < todas.Count; i += 2) elegidas.Add(todas[i]);
        return elegidas;
    }

    private static int Numero(Transform casa)
    {
        Match m = Regex.Match(casa.name, @"\d+");
        return m.Success ? int.Parse(m.Value) : 0;
    }

    /// <summary>Dirección hacia el sol (la luz direccional más intensa), o hacia arriba si no hay.</summary>
    private static Vector3 DireccionSol()
    {
        Light sol = null;
        foreach (Light l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional && l.isActiveAndEnabled && (sol == null || l.intensity > sol.intensity))
                sol = l;
        if (sol == null) return Vector3.up;
        Vector3 d = -sol.transform.forward;
        return d.y > 0.05f ? d.normalized : Vector3.up;
    }

    private struct Impacto
    {
        public Vector3 punto;
        public Vector3 normal;
    }

    /// <summary>
    /// Busca la cara del techo más grande y mejor orientada al sol (lanzando rayos hacia abajo sobre la casa)
    /// y acomoda ahí una cuadrícula de paneles. Devuelve el grupo creado, o null si no hubo techo adecuado.
    /// </summary>
    private static Transform PonerEnCasa(Transform casa, GameObject modelo, Material mat, Vector3 haciaSol, Transform raiz)
    {
        Bounds b = S.Limites(casa.gameObject);
        float alturaMinima = b.min.y + b.size.y * 0.45f; // sólo la parte alta (techo principal, no porches)
        const int N = 28;
        var impactos = new List<Impacto>();
        for (int i = 0; i < N; i++)
        for (int j = 0; j < N; j++)
        {
            Vector3 o = new Vector3(
                Mathf.Lerp(b.min.x, b.max.x, (i + 0.5f) / N),
                b.max.y + 1f,
                Mathf.Lerp(b.min.z, b.max.z, (j + 0.5f) / N));
            if (!PrimerImpactoEnCasa(o, b.size.y + 2f, casa, out RaycastHit hit)) continue;
            if (hit.point.y < alturaMinima || hit.normal.y < 0.4f) continue; // paredes o muy empinado
            impactos.Add(new Impacto { punto = hit.point, normal = hit.normal });
        }
        if (impactos.Count < 6) return null;

        // Agrupar por orientación (caras del techo) y elegir la mejor: grande y mirando al sol.
        var grupos = impactos.GroupBy(h => new Vector3Int(
            Mathf.RoundToInt(h.normal.x * 8f), Mathf.RoundToInt(h.normal.y * 8f), Mathf.RoundToInt(h.normal.z * 8f)));
        List<Impacto> cara = null;
        float mejor = float.NegativeInfinity;
        foreach (var gr in grupos)
        {
            List<Impacto> lista = gr.ToList();
            if (lista.Count < 6) continue;
            Vector3 n = Promedio(lista.Select(h => h.normal)).normalized;
            float puntaje = lista.Count * (0.4f + 0.6f * Mathf.Max(0f, Vector3.Dot(n, haciaSol)));
            if (puntaje > mejor)
            {
                mejor = puntaje;
                cara = lista;
            }
        }
        if (cara == null) return null;

        // Ejes de la cara: 'a' corre a lo largo del techo (horizontal) y 'd' sube por la pendiente.
        Vector3 normal = Promedio(cara.Select(h => h.normal)).normalized;
        Vector3 a = Vector3.Cross(Vector3.up, normal);
        if (a.sqrMagnitude < 0.01f) a = S.Plano(casa.right); // techo plano
        a = Vector3.ProjectOnPlane(a, normal).normalized;
        Vector3 d = Vector3.Cross(normal, a).normalized;

        Vector3 centroide = Promedio(cara.Select(h => h.punto));
        float minA = float.MaxValue, maxA = float.MinValue, minD = float.MaxValue, maxD = float.MinValue;
        foreach (Impacto h in cara)
        {
            Vector3 v = h.punto - centroide;
            float pa = Vector3.Dot(v, a), pd = Vector3.Dot(v, d);
            minA = Mathf.Min(minA, pa); maxA = Mathf.Max(maxA, pa);
            minD = Mathf.Min(minD, pd); maxD = Mathf.Max(maxD, pd);
        }
        Vector3 centro = centroide + a * ((minA + maxA) * 0.5f) + d * ((minD + maxD) * 0.5f);
        float largoCara = (maxA - minA) * 0.8f; // margen para no salirse del techo
        float altoCara = (maxD - minD) * 0.75f;

        // Grupo de paneles de esta casa, alineado con la cara del techo (su "arriba" = normal del techo).
        GameObject g = new GameObject("Paneles " + casa.name);
        g.transform.SetParent(raiz, false);
        g.transform.SetPositionAndRotation(centro, Quaternion.LookRotation(d, normal));

        // Una pieza de muestra para medir el modelo.
        Transform muestra = Pieza(modelo, mat, g.transform, out Vector3 tam);
        if (muestra == null)
        {
            Object.DestroyImmediate(g);
            return null;
        }

        // Tamaño real de panel; si el techo es chico, se reduce hasta que quepa al menos uno.
        float escala = LargoPanel * K / Mathf.Max(tam.x, tam.z, 0.0001f);
        escala = Mathf.Min(escala, largoCara / Mathf.Max(tam.x, 0.0001f), altoCara / Mathf.Max(tam.z, 0.0001f));
        if (escala <= 0f)
        {
            Object.DestroyImmediate(g);
            return null;
        }
        float paso = 1.08f; // pequeña separación entre paneles
        float ancho = tam.x * escala, fondo = tam.z * escala;
        int columnas = Mathf.Clamp(Mathf.FloorToInt(largoCara / (ancho * paso)), 1, MaxPorFila);
        int filas = Mathf.Clamp(Mathf.FloorToInt(altoCara / (fondo * paso)), 1, MaxFilas);

        Object.DestroyImmediate(muestra.gameObject);
        for (int f = 0; f < filas; f++)
        for (int c = 0; c < columnas; c++)
        {
            Transform p = Pieza(modelo, mat, g.transform, out _);
            p.localScale *= escala;
            p.name = $"Panel solar {f * columnas + c + 1}";
            Vector3 local = new Vector3((c - (columnas - 1) * 0.5f) * ancho * paso, 0f,
                (f - (filas - 1) * 0.5f) * fondo * paso);
            // La pieza ya tiene su base en (0,0,0): se desplaza dentro del grupo y se separa un poco del techo.
            p.localPosition = p.localPosition * escala + local + Vector3.up * 0.03f * K;
        }
        return g.transform;
    }

    /// <summary>Primer impacto hacia abajo que pertenezca a la casa (ignora árboles u otros objetos encima).</summary>
    private static bool PrimerImpactoEnCasa(Vector3 origen, float largo, Transform casa, out RaycastHit hit)
    {
        RaycastHit[] hits = Physics.RaycastAll(origen, Vector3.down, largo, ~0, QueryTriggerInteraction.Ignore);
        hit = default;
        if (hits.Length == 0) return false;
        System.Array.Sort(hits, (x, y) => x.distance.CompareTo(y.distance));
        if (!hits[0].collider.transform.IsChildOf(casa)) return false; // algo tapa el techo (un árbol, por ejemplo)
        hit = hits[0];
        return true;
    }

    /// <summary>
    /// Instancia el modelo dentro de 'padre' con su base centrada en el origen local del padre.
    /// 'tam' es su tamaño en unidades locales del padre (antes de escalar).
    /// </summary>
    private static Transform Pieza(GameObject modelo, Material mat, Transform padre, out Vector3 tam)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        go.name = "Panel solar";
        foreach (Animator an in go.GetComponentsInChildren<Animator>(true)) Object.DestroyImmediate(an);
        foreach (Animation an in go.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(an);
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = mat;
            r.sharedMaterials = mats;
        }

        go.transform.SetParent(padre, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        // Medir en el espacio local del padre.
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0)
        {
            Object.DestroyImmediate(go);
            tam = Vector3.zero;
            return null;
        }
        Bounds lb = new Bounds(padre.InverseTransformPoint(rs[0].bounds.center), Vector3.zero);
        foreach (Renderer r in rs)
        {
            Bounds wb = r.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 esquina = new Vector3(
                    (i & 1) == 0 ? wb.min.x : wb.max.x,
                    (i & 2) == 0 ? wb.min.y : wb.max.y,
                    (i & 4) == 0 ? wb.min.z : wb.max.z);
                lb.Encapsulate(padre.InverseTransformPoint(esquina));
            }
        }
        tam = lb.size;
        // Base centrada en el origen.
        go.transform.localPosition = -new Vector3(lb.center.x, lb.min.y, lb.center.z);
        return go.transform;
    }

    private static Vector3 Promedio(IEnumerable<Vector3> vs)
    {
        Vector3 s = Vector3.zero;
        int n = 0;
        foreach (Vector3 v in vs)
        {
            s += v;
            n++;
        }
        return n > 0 ? s / n : Vector3.zero;
    }

    /// <summary>Material URP con las texturas del paquete del panel (color, normal y metálico).</summary>
    private static Material MaterialPanel()
    {
        string rutaNormal = CarpetaTexturas + "SolarPanel_Normal.png";
        if (AssetImporter.GetAtPath(rutaNormal) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
        string rutaMetal = CarpetaTexturas + "SolarPanel_Metalness.png";
        if (AssetImporter.GetAtPath(rutaMetal) is TextureImporter tm && tm.sRGBTexture)
        {
            tm.sRGBTexture = false; // datos, no color
            tm.SaveAndReimport();
        }

        Material m = S.Mat("VR_PanelSolarModelo", Color.white, 0.6f);
        Texture2D albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(CarpetaTexturas + "SolarPanel_Albedo.png");
        Texture2D normal = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaNormal);
        Texture2D metal = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaMetal);
        if (albedo != null)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo);
        }
        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
        }
        if (metal != null && m.HasProperty("_MetallicGlossMap"))
        {
            m.SetTexture("_MetallicGlossMap", metal);
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
        }
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }
}
