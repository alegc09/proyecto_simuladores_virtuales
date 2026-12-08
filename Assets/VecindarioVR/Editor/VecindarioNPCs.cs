using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 7. NPCs caminando por el vecindario".
/// Toma los personajes de Mixamo (FBX "With Skin" con la animación de caminar "In Place") y:
///   1. Los configura como Humanoid, con la animación en bucle.
///   2. Les arma un material con las texturas que están junto al modelo (Color, NormalGL, ORM), porque
///      Mixamo guarda las texturas como rutas a la carpeta de Descargas y en Unity se ven sin color.
///   3. Calcula un circuito por la orilla de las calles (EasyRoads3D) que pasa cerca de las casas.
///   4. Coloca un NPC por personaje, repartidos a lo largo del circuito, con <see cref="NPCCaminante"/>.
/// Personajes: los FBX seleccionados en la ventana Project o, si no hay, todos los "*_Walking.fbx".
/// Volver a usarlo reemplaza a los NPCs anteriores.
/// </summary>
public static class VecindarioNPCs
{
    internal const string NombreRaiz = "NPCs caminando";
    private const float K = S.Escala;
    private const float AlturaPersona = 1.7f;     // m humanos
    private const float VelocidadPaso = 1.3f;     // m/s humanos
    private const float VelocidadNaturalAnimacion = 1.35f; // m/s humanos a los que la animación "Walking" no patina

    [MenuItem(S.Menu + "7. NPCs caminando por el vecindario", priority = 7)]
    public static void Crear()
    {
        List<string> modelos = ModelosElegidos();
        if (modelos.Count == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "No encontré personajes. Selecciona en la ventana Project los FBX descargados de Mixamo " +
                "(con la animación de caminar) o nómbralos terminando en \"_Walking.fbx\".", "OK");
            return;
        }

        // --- 1 y 2: configurar cada modelo ---
        var listos = new List<(string ruta, GameObject modelo, AnimatorController ctrl)>();
        var avisos = new List<string>();
        try
        {
            for (int i = 0; i < modelos.Count; i++)
            {
                EditorUtility.DisplayProgressBar("Vecindario VR", $"Configurando {Path.GetFileName(modelos[i])}...",
                    i / (float)modelos.Count);
                AnimatorController ctrl = ConfigurarModelo(modelos[i], avisos);
                GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(modelos[i]);
                if (ctrl != null && modelo != null) listos.Add((modelos[i], modelo, ctrl));
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }
        if (listos.Count == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR", "No pude preparar ningún personaje:\n" + string.Join("\n", avisos), "OK");
            return;
        }

        // --- 3: circuito por la orilla de las calles ---
        List<Vector3> ruta;
        List<Collider> temporales = S.CollidersTemporales();
        try
        {
            EditorUtility.DisplayProgressBar("Vecindario VR", "Calculando el circuito por las calles...", 0.5f);
            ruta = Circuito(out string error);
            if (ruta == null)
            {
                EditorUtility.DisplayDialog("Vecindario VR", error, "OK");
                return;
            }
        }
        finally
        {
            S.QuitarCollidersTemporales(temporales);
            EditorUtility.ClearProgressBar();
        }

        // --- 4: colocar los NPCs ---
        Undo.SetCurrentGroupName("NPCs caminando");
        int grupo = Undo.GetCurrentGroup();
        GameObject viejo = S.BuscarPorNombre(NombreRaiz);
        if (viejo != null) Undo.DestroyObjectImmediate(viejo);

        GameObject raiz = new GameObject(NombreRaiz);
        Undo.RegisterCreatedObjectUndo(raiz, "Crear NPCs");
        Vector3[] puntos = ruta.ToArray();
        for (int k = 0; k < listos.Count; k++)
        {
            string nombre = Path.GetFileNameWithoutExtension(listos[k].ruta).Replace("_Walking", "").Replace("_walking", "");
            GameObject npc = new GameObject("NPC " + nombre);
            npc.transform.SetParent(raiz.transform, false);

            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(listos[k].modelo);
            inst.transform.SetParent(npc.transform, false);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;
            QuitarExtras(inst);

            // Tamaño de una persona (el vecindario está a escala ×5) y pies en el suelo.
            Bounds b = S.Limites(inst);
            if (b.size.y > 0.0001f) inst.transform.localScale *= AlturaPersona * K / b.size.y;
            b = S.Limites(inst);
            inst.transform.localPosition = new Vector3(0f, npc.transform.position.y - b.min.y, 0f);

            Animator an = inst.GetComponent<Animator>();
            if (an == null) an = inst.AddComponent<Animator>();
            an.runtimeAnimatorController = listos[k].ctrl;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;

            NPCCaminante cam = npc.AddComponent<NPCCaminante>();
            cam.puntos = puntos;
            cam.velocidad = VelocidadPaso * K;
            cam.velocidadAnimacion = VelocidadNaturalAnimacion * K;
            cam.indiceInicial = k * puntos.Length / listos.Count;
            int i0 = cam.indiceInicial % puntos.Length;
            Vector3 dir = S.Plano(puntos[(i0 + 1) % puntos.Length] - puntos[i0]);
            npc.transform.SetPositionAndRotation(puntos[i0], Quaternion.LookRotation(dir));
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = raiz;

        EditorUtility.DisplayDialog("Vecindario VR",
            $"Listo: {listos.Count} NPC(s) caminando en un circuito de {puntos.Length} puntos por la orilla de las calles: " +
            string.Join(", ", listos.Select(l => Path.GetFileNameWithoutExtension(l.ruta))) + ".\n" +
            (avisos.Count == 0 ? "" : "\nAVISO:\n" + string.Join("\n", avisos) + "\n") +
            "\nSelecciona un NPC para ver su circuito (línea azul) en la vista Scene.\nGuarda la escena (Ctrl+S).", "OK");
    }

    // ------------------------------------------------------------------
    // Modelos
    // ------------------------------------------------------------------

    private static List<string> ModelosElegidos()
    {
        var rutas = new List<string>();
        foreach (Object o in Selection.objects)
        {
            string r = AssetDatabase.GetAssetPath(o);
            if (r.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && !rutas.Contains(r)) rutas.Add(r);
        }
        if (rutas.Count > 0) return rutas;

        foreach (string guid in AssetDatabase.FindAssets("t:Model", new[] { "Assets" }))
        {
            string r = AssetDatabase.GUIDToAssetPath(guid);
            string n = Path.GetFileNameWithoutExtension(r).ToLowerInvariant();
            if (r.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase) && n.EndsWith("_walking")) rutas.Add(r);
        }
        return rutas;
    }

    /// <summary>
    /// Por si el modelo aún trae cámaras, luces, micrófonos o colisiones (por ejemplo, de una exportación
    /// de Blender): se quitan del NPC para que no tomen la vista del jugador ni cambien la iluminación.
    /// </summary>
    internal static void QuitarExtras(GameObject inst)
    {
        bool hay = inst.GetComponentsInChildren<Camera>(true).Length > 0 ||
                   inst.GetComponentsInChildren<Light>(true).Length > 0 ||
                   inst.GetComponentsInChildren<AudioListener>(true).Length > 0 ||
                   inst.GetComponentsInChildren<Collider>(true).Length > 0;
        if (!hay) return;
        if (PrefabUtility.IsPartOfPrefabInstance(inst))
            PrefabUtility.UnpackPrefabInstance(inst, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        foreach (AudioListener a in inst.GetComponentsInChildren<AudioListener>(true)) Object.DestroyImmediate(a);
        foreach (Camera c in inst.GetComponentsInChildren<Camera>(true))
        {
            GameObject go = c.gameObject;
            Object.DestroyImmediate(c);
            if (go != inst && go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                Object.DestroyImmediate(go);
        }
        foreach (Light l in inst.GetComponentsInChildren<Light>(true))
        {
            GameObject go = l.gameObject;
            Object.DestroyImmediate(l);
            if (go != inst && go.transform.childCount == 0 && go.GetComponents<Component>().Length == 1)
                Object.DestroyImmediate(go);
        }
        foreach (Collider c in inst.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
    }

    /// <summary>Humanoid + animación en bucle + material con sus texturas. Devuelve el Animator Controller.</summary>
    private static AnimatorController ConfigurarModelo(string ruta, List<string> avisos)
    {
        ModelImporter imp = AssetImporter.GetAtPath(ruta) as ModelImporter;
        if (imp == null)
        {
            avisos.Add($"• {ruta}: no es un modelo.");
            return null;
        }

        // Blender exporta por defecto su cámara y su luz, y Mixamo las conserva: no se importan.
        // (Una cámara dentro del NPC reemplaza la vista del jugador, y la luz lo deja sobreexpuesto.)
        imp.importCameras = false;
        imp.importLights = false;
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = true;
        ModelImporterClipAnimation[] clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.loopTime = true;
            c.lockRootRotation = true;     // sin giros ni desplazamientos de la animación: el script la mueve
            c.lockRootHeightY = true;
            c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true;
            c.keepOriginalPositionY = true;
            c.keepOriginalPositionXZ = true;
        }
        imp.clipAnimations = clips;

        Material mat = MaterialDesdeTexturas(ruta, avisos);
        if (mat != null)
            foreach (Object o in AssetDatabase.LoadAllAssetRepresentationsAtPath(ruta))
                if (o is Material)
                    imp.AddRemap(new AssetImporter.SourceAssetIdentifier(o), mat);
        imp.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            avisos.Add($"• {Path.GetFileName(ruta)}: Unity no pudo crear el esqueleto Humanoid (revisa el Rig en el Inspector).");

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null)
        {
            avisos.Add($"• {Path.GetFileName(ruta)}: no trae animación. Descárgalo de Mixamo con la animación de caminar.");
            return null;
        }

        string rutaCtrl = Path.Combine(Path.GetDirectoryName(ruta), Path.GetFileNameWithoutExtension(ruta) + "_Caminar.controller")
            .Replace('\\', '/');
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(rutaCtrl) != null) AssetDatabase.DeleteAsset(rutaCtrl);
        return AnimatorController.CreateAnimatorControllerAtPathWithClip(rutaCtrl, clip);
    }

    /// <summary>
    /// Busca junto al modelo (en su carpeta y subcarpetas) las texturas Color, NormalGL y ORM
    /// (como vienen de Tripo / glTF) y arma un material URP Lit.
    /// </summary>
    private static Material MaterialDesdeTexturas(string rutaModelo, List<string> avisos)
    {
        string carpeta = Path.GetDirectoryName(rutaModelo).Replace('\\', '/');
        string[] pngs = Directory.GetFiles(carpeta, "*.png", SearchOption.AllDirectories)
            .Select(p => p.Replace('\\', '/')).ToArray();
        string Buscar(System.Func<string, bool> f) => pngs.FirstOrDefault(p => f(Path.GetFileName(p).ToLowerInvariant()));

        string color = Buscar(n => n.StartsWith("color") || n.Contains("albedo") || n.Contains("basecolor") || n.Contains("diffuse"));
        string normal = Buscar(n => n.StartsWith("normal"));
        string rugosidad = Buscar(n => n.Contains("orm") && n.Contains("channels=g"));
        string metal = Buscar(n => n.Contains("orm") && n.Contains("channels=b"));
        if (color == null)
        {
            avisos.Add($"• {Path.GetFileName(rutaModelo)}: no encontré su textura de color junto al modelo; se queda con el material de Mixamo.");
            return null;
        }

        if (normal != null && AssetImporter.GetAtPath(normal) is TextureImporter tn && tn.textureType != TextureImporterType.NormalMap)
        {
            tn.textureType = TextureImporterType.NormalMap;
            tn.SaveAndReimport();
        }

        string nombre = Path.GetFileNameWithoutExtension(rutaModelo);
        string rutaMS = rugosidad != null && metal != null
            ? CrearMetalSuavidad(metal, rugosidad, $"{carpeta}/{nombre}_MetalSuavidad.png")
            : null;

        string rutaMat = $"{carpeta}/{nombre}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(rutaMat);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, rutaMat);
        }
        Texture2D tColor = AssetDatabase.LoadAssetAtPath<Texture2D>(color);
        if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tColor);
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tColor);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
        if (normal != null && m.HasProperty("_BumpMap"))
        {
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(normal));
            m.EnableKeyword("_NORMALMAP");
        }
        if (rutaMS != null && m.HasProperty("_MetallicGlossMap"))
        {
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(rutaMS));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", 1f); // la suavidad la da el canal alfa de la textura
        }
        else if (m.HasProperty("_Smoothness"))
        {
            m.SetFloat("_Smoothness", 0.3f);
        }
        EditorUtility.SetDirty(m);
        AssetDatabase.SaveAssets();
        return m;
    }

    /// <summary>URP usa metálico en R y suavidad en A: se combinan los canales B (metal) y G (rugosidad) del ORM.</summary>
    private static string CrearMetalSuavidad(string rutaMetal, string rutaRugosidad, string destino)
    {
        if (File.Exists(destino)) return destino;
        var tm = new Texture2D(2, 2);
        var tr = new Texture2D(2, 2);
        if (!tm.LoadImage(File.ReadAllBytes(rutaMetal)) || !tr.LoadImage(File.ReadAllBytes(rutaRugosidad)) ||
            tm.width != tr.width || tm.height != tr.height)
            return null;

        Color32[] pm = tm.GetPixels32(), pr = tr.GetPixels32();
        var salida = new Color32[pm.Length];
        for (int i = 0; i < pm.Length; i++)
            salida[i] = new Color32(pm[i].r, 0, 0, (byte)(255 - pr[i].r));
        var t = new Texture2D(tm.width, tm.height, TextureFormat.RGBA32, false);
        t.SetPixels32(salida);
        File.WriteAllBytes(destino, t.EncodeToPNG());
        Object.DestroyImmediate(tm);
        Object.DestroyImmediate(tr);
        Object.DestroyImmediate(t);

        AssetDatabase.ImportAsset(destino);
        if (AssetImporter.GetAtPath(destino) is TextureImporter ti)
        {
            ti.sRGBTexture = false; // datos, no color
            ti.SaveAndReimport();
        }
        return destino;
    }

    // ------------------------------------------------------------------
    // Circuito
    // ------------------------------------------------------------------

    /// <summary>
    /// Circuito cerrado por las calles que pasa frente a las casas (vecino más cercano), desplazado a la
    /// orilla derecha de la calle (por fuera, como banqueta, si hay lugar; si no, pegado a la orilla).
    /// </summary>
    internal static List<Vector3> Circuito(out string error)
    {
        error = null;
        Physics.SyncTransforms();
        var calles = new CaminoPorCalles(2f * K);
        if (calles.CantidadSuperficies == 0)
        {
            error = "No encontré las calles (\"Road Network\" de EasyRoads3D) con colisión; no puedo trazar el circuito.";
            return null;
        }

        // Puntos de calle frente a cada casa, en orden de vecino más cercano.
        var pendientes = new List<Vector3>();
        foreach (Transform t in S.TodosLosObjetos())
            if (t.gameObject.activeInHierarchy && S.EsCasa(t) &&
                calles.MasCercana(S.Limites(t.gameObject).center, 30f * K, out Vector3 p) &&
                pendientes.All(q => (q - p).sqrMagnitude > (6f * K) * (6f * K)))
                pendientes.Add(p);
        if (pendientes.Count < 3)
        {
            error = "Encontré muy pocas casas junto a las calles para armar un circuito.";
            return null;
        }
        var anclas = new List<Vector3> { pendientes[0] };
        pendientes.RemoveAt(0);
        while (pendientes.Count > 0)
        {
            Vector3 u = anclas[anclas.Count - 1];
            int mejor = 0;
            for (int i = 1; i < pendientes.Count; i++)
                if ((pendientes[i] - u).sqrMagnitude < (pendientes[mejor] - u).sqrMagnitude) mejor = i;
            anclas.Add(pendientes[mejor]);
            pendientes.RemoveAt(mejor);
        }

        // Centro de la calle de casa en casa (y de regreso a la primera).
        var centro = new List<Vector3>();
        for (int i = 0; i < anclas.Count; i++)
        {
            Vector3 a = anclas[i], b = anclas[(i + 1) % anclas.Count];
            centro.Add(a);
            List<Vector3> medio = calles.Buscar(a, b);
            if (medio != null) centro.AddRange(medio);
        }

        // Suavizar el zigzag de las celdas.
        var suave = new List<Vector3>(centro.Count);
        for (int i = 0; i < centro.Count; i++)
        {
            Vector3 s = Vector3.zero;
            for (int d = -2; d <= 2; d++) s += centro[(i + d + centro.Count) % centro.Count];
            suave.Add(s / 5f);
        }

        // Desplazar a la orilla derecha.
        var vacio = new HashSet<Collider>();
        var ruta = new List<Vector3>();
        for (int i = 0; i < suave.Count; i++)
        {
            Vector3 p = suave[i];
            Vector3 dir = S.Plano(suave[(i + 1) % suave.Count] - suave[(i - 1 + suave.Count) % suave.Count]);
            Vector3 derecha = new Vector3(dir.z, 0f, -dir.x);
            calles.Bordes(p, dir, out float izq, out float der, 25f * K);

            Vector3 fuera = p + derecha * (der + 1.0f * K);
            fuera.y = S.Suelo(fuera);
            float alturaCalle = calles.AlturaEn(p);
            if (float.IsNaN(alturaCalle)) alturaCalle = S.Suelo(p);
            bool sirve = !calles.EsCalle(fuera) && Mathf.Abs(fuera.y - alturaCalle) < 0.8f * K &&
                         S.Despejado(fuera, new Vector3(0.4f, 0.9f, 0.4f) * K, Quaternion.identity, vacio);

            Vector3 q = sirve ? fuera : p + derecha * Mathf.Max(0f, der - 0.3f * K);
            if (!sirve) q.y = float.IsNaN(calles.AlturaEn(q)) ? S.Suelo(q) : calles.AlturaEn(q);

            // Sin puntos demasiado juntos.
            if (ruta.Count == 0 || UtilRecorrido.DistanciaPlana(ruta[ruta.Count - 1], q) > 1.5f * K) ruta.Add(q);
        }

        if (ruta.Count < 4)
        {
            error = "El circuito por las calles salió demasiado corto.";
            return null;
        }
        return ruta;
    }
}
