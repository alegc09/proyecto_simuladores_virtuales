using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 9. Corregir texturas blancas y el perrito".
///   • Casa low poly: sus materiales apuntaban a texturas que ya no existen (las texturas recibieron
///     identificadores nuevos al copiar el paquete sin sus .meta). Se vuelven a asignar por carpeta.
///   • Personajes de Mixamo que se ven blancos: sus texturas vienen dentro del FBX; se extraen a
///     VecindarioVR/Personajes/Texturas y, si Unity no las asigna solo, se arma un material URP con ellas.
///   • Perrito: se vuelve a crear con la pose de caminar (su pose de reposo en el .glb está rota).
/// </summary>
public static class VecindarioCorregirModelos
{
    private const string CarpetaCasa = "Assets/Static Soul Studio/Low Poly House - Sample";
    private const string CarpetaTexturas = S.Carpeta + "/Personajes/Texturas";

    private static readonly string[] ModelosPersonajes =
    {
        "Assets/Frieren_Walking.fbx", "Assets/Jet_Jogging.fbx", "Assets/NPC_Sitting.fbx",
        "Assets/Panam_Walk In Circle.fbx", "Assets/NPC_Walk.fbx", "Assets/NPC_Standing Greeting.fbx",
    };

    [MenuItem(S.Menu + "9. Corregir texturas blancas y el perrito", priority = 9)]
    public static void Corregir()
    {
        var informe = new List<string>();
        var avisos = new List<string>();
        try
        {
            EditorUtility.DisplayProgressBar("Vecindario VR", "Materiales de la casa...", 0.05f);
            CorregirCasa(informe, avisos);
            for (int i = 0; i < ModelosPersonajes.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Vecindario VR", $"Texturas de {Path.GetFileName(ModelosPersonajes[i])}...",
                    0.1f + 0.8f * i / ModelosPersonajes.Length);
                CorregirPersonaje(ModelosPersonajes[i], informe, avisos);
            }
            EditorUtility.DisplayProgressBar("Vecindario VR", "Perrito...", 0.95f);
            RehacerPerro(informe, avisos);
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        AssetDatabase.SaveAssets();

        string texto = string.Join("\n", informe) + (avisos.Count == 0 ? "" : "\n\nAVISOS:\n" + string.Join("\n", avisos));
        Debug.Log("[Vecindario VR] Corrección de modelos:\n" + texto);
        EditorUtility.DisplayDialog("Vecindario VR", texto + "\n\nGuarda la escena (Ctrl+S).", "OK");
    }

    // ------------------------------------------------------------------
    // Casa
    // ------------------------------------------------------------------

    private static void CorregirCasa(List<string> informe, List<string> avisos)
    {
        // Material → carpeta de sus texturas.
        var mapa = new Dictionary<string, string> { { "Bricks", "bricks" }, { "Colors", "colors" }, { "Detailed", "detailed" }, { "Roofs", "roofs" } };
        int hechos = 0;
        foreach (var par in mapa)
        {
            Material m = AssetDatabase.LoadAssetAtPath<Material>($"{CarpetaCasa}/Built-in/Material/{par.Key}.mat");
            string carpeta = $"{CarpetaCasa}/Texture/{par.Value}";
            if (m == null || !AssetDatabase.IsValidFolder(carpeta))
            {
                avisos.Add($"• Casa: no encontré el material {par.Key} o la carpeta {carpeta}.");
                continue;
            }
            string[] pngs = AssetDatabase.FindAssets("t:Texture2D", new[] { carpeta }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
            string Con(string palabra) => pngs.FirstOrDefault(p => Path.GetFileNameWithoutExtension(p).EndsWith(palabra));

            Texture2D color = Cargar(Con("BaseColor"));
            Texture2D normal = Cargar(Con("Normal"), true);
            Texture2D ao = Cargar(Con("AO"));
            if (color == null)
            {
                avisos.Add($"• Casa: no encontré la textura de color de {par.Key}.");
                continue;
            }

            if (m.shader == null || m.shader.name != "Universal Render Pipeline/Lit")
                m.shader = Shader.Find("Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", color);
            m.SetTexture("_MainTex", color);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", normal);
            if (normal != null) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
            m.SetTexture("_OcclusionMap", ao);
            if (ao != null) m.EnableKeyword("_OCCLUSIONMAP"); else m.DisableKeyword("_OCCLUSIONMAP");
            // Las texturas de metal/rugosidad vienen separadas (URP las quiere juntas) y el relieve no hace falta.
            m.SetTexture("_MetallicGlossMap", null);
            m.SetTexture("_ParallaxMap", null);
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.DisableKeyword("_METALLICGLOSSMAP");
            m.DisableKeyword("_PARALLAXMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.2f);
            EditorUtility.SetDirty(m);
            hechos++;
        }
        informe.Add($"• Casa low poly: {hechos} de {mapa.Count} materiales con sus texturas otra vez.");
    }

    private static Texture2D Cargar(string ruta, bool esNormal = false)
    {
        if (string.IsNullOrEmpty(ruta)) return null;
        if (esNormal && AssetImporter.GetAtPath(ruta) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
    }

    // ------------------------------------------------------------------
    // Personajes
    // ------------------------------------------------------------------

    private static bool SinTextura(Material m) =>
        m != null && (m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") == null : m.mainTexture == null);

    private static Material[] MaterialesUsados(string ruta)
    {
        GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
        if (go == null) return new Material[0];
        return go.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials).Where(m => m != null).Distinct().ToArray();
    }

    private static void CorregirPersonaje(string ruta, List<string> informe, List<string> avisos)
    {
        string nombre = Path.GetFileNameWithoutExtension(ruta);
        if (!(AssetImporter.GetAtPath(ruta) is ModelImporter imp))
        {
            avisos.Add($"• No encontré {ruta}.");
            return;
        }
        if (!MaterialesUsados(ruta).Any(SinTextura))
        {
            informe.Add($"• {nombre}: ya tenía sus texturas.");
            return;
        }

        // 1. Sacar las texturas que vienen dentro del FBX y dejar que Unity las asigne.
        string carpeta = $"{CarpetaTexturas}/{nombre}";
        S.CrearCarpeta(carpeta);
        imp.ExtractTextures(carpeta);
        AssetDatabase.Refresh();
        string[] pngs = AssetDatabase.FindAssets("t:Texture2D", new[] { carpeta }).Select(AssetDatabase.GUIDToAssetPath).ToArray();
        foreach (string p in pngs.Where(p => Path.GetFileName(p).ToLowerInvariant().Contains("normal")))
            Cargar(p, true);
        if (pngs.Length == 0)
        {
            avisos.Add($"• {nombre}: no pude sacar texturas del FBX.");
            return;
        }
        imp.materialSearch = ModelImporterMaterialSearch.Everywhere;
        imp.SaveAndReimport();
        if (!MaterialesUsados(ruta).Any(SinTextura))
        {
            informe.Add($"• {nombre}: texturas extraídas ({pngs.Length}) y asignadas.");
            return;
        }

        // 2. Si Unity no las asignó, armar un material URP por cada material que siga blanco.
        string[] colores = pngs.Where(p => EsColor(Path.GetFileNameWithoutExtension(p))).OrderBy(p => p).ToArray();
        if (colores.Length == 0)
        {
            avisos.Add($"• {nombre}: entre sus texturas no encontré una de color.");
            return;
        }
        Material[] blancos = MaterialesUsados(ruta).Where(SinTextura).ToArray();
        for (int i = 0; i < blancos.Length; i++)
        {
            string n = blancos[i].name.ToLowerInvariant();
            string color = colores.Length == 1 ? colores[0]
                : n.Contains("hair") ? colores.FirstOrDefault(c => c.Contains("1002") || c.ToLowerInvariant().Contains("hair"))
                : n.Contains("body") ? colores.FirstOrDefault(c => c.Contains("1001") || c.ToLowerInvariant().Contains("body"))
                : null;
            color = color ?? colores[Mathf.Min(i, colores.Length - 1)];
            string normal = BuscarNormal(color, pngs);

            Material m = MaterialURP($"{carpeta}/{nombre}_{blancos[i].name}.mat", Cargar(color), Cargar(normal, true),
                n.Contains("hair") || n.Contains("lash"));
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), blancos[i].name), m);
        }
        imp.SaveAndReimport();
        bool sigue = MaterialesUsados(ruta).Any(SinTextura);
        if (sigue) avisos.Add($"• {nombre}: algunos materiales siguen sin textura.");
        else informe.Add($"• {nombre}: {blancos.Length} material(es) URP armados con sus texturas.");
    }

    private static bool EsColor(string n)
    {
        n = n.ToLowerInvariant();
        return n.StartsWith("color") || n.Contains("diffuse") || n.Contains("basecolor") || n.Contains("albedo");
    }

    private static string BuscarNormal(string color, string[] pngs)
    {
        string n = Path.GetFileName(color);
        string[] intentos =
        {
            n.Replace("Color_", "NormalGL_"), n.Replace("Diffuse", "Normal"), n.Replace("BaseColor", "Normal"),
        };
        return pngs.FirstOrDefault(p => intentos.Contains(Path.GetFileName(p)) && Path.GetFileName(p) != n);
    }

    private static Material MaterialURP(string ruta, Texture2D color, Texture2D normal, bool recorte)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, ruta);
        }
        m.SetTexture("_BaseMap", color);
        m.SetTexture("_MainTex", color);
        m.SetColor("_BaseColor", Color.white);
        if (normal != null)
        {
            m.SetTexture("_BumpMap", normal);
            m.EnableKeyword("_NORMALMAP");
        }
        m.SetFloat("_Metallic", 0f);
        m.SetFloat("_Smoothness", 0.25f);
        if (recorte) // pelo y pestañas: recortar lo transparente
        {
            m.SetFloat("_AlphaClip", 1f);
            m.SetFloat("_Cutoff", 0.5f);
            m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            m.SetFloat("_Cull", 0f); // doble cara
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------
    // Perrito
    // ------------------------------------------------------------------

    private static void RehacerPerro(List<string> informe, List<string> avisos)
    {
        GameObject raiz = S.BuscarPorNombre("Modelos nuevos");
        if (raiz == null)
        {
            avisos.Add("• Perrito: no encontré \"Modelos nuevos\"; usa primero el menú 8.");
            return;
        }
        Transform viejo = raiz.transform.Find("Perrito");
        GameObject dueno = null;
        Vector3[] puntos = null;
        int baseIndice = 0;
        if (viejo != null)
        {
            MascotaSigue ms = viejo.GetComponent<MascotaSigue>();
            if (ms != null && ms.dueno != null) dueno = ms.dueno.gameObject;
            NPCCaminante nc = viejo.GetComponent<NPCCaminante>();
            if (nc != null)
            {
                puntos = nc.puntos;
                baseIndice = nc.indiceInicial - (nc.puntos != null ? nc.puntos.Length / 2 : 0);
            }
            Undo.DestroyObjectImmediate(viejo.gameObject);
        }
        if (dueno == null)
        {
            Transform d = raiz.transform.Find("NPC Paseando al perrito");
            if (d != null) dueno = d.gameObject;
        }

        GameObject perro = VecindarioModelosNuevos.CrearPerro(raiz.transform, avisos);
        if (perro == null) return;
        Undo.RegisterCreatedObjectUndo(perro, "Perrito");
        VecindarioModelosNuevos.ConfigurarPaseo(perro, dueno, puntos, baseIndice, informe);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
    }
}
