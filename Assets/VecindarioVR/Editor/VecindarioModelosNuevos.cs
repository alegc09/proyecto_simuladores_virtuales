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
/// Menú "Vecindario VR > 8. Agregar NPCs nuevos, casas, perrito y auto".
/// Coloca los modelos que se agregaron después del recorrido:
///   • Caminan por el circuito de las banquetas (el mismo del NPC Lara): Frieren_Walking, NPC_Walk y
///     Jet_Jogging (trotando un poco más rápido, por el lado de la calle para no atravesar a los demás).
///   • El perrito (puppy_walking.glb) camina junto a NPC_Walk, como si lo sacara a pasear.
///   • En su lugar: NPC_Standing Greeting saluda frente a la salida de la casa donde empieza el jugador,
///     NPC_Sitting espera sentado en la banca de la parada del eco-bus y Panam_Walk In Circle da vueltas
///     cerca del parque (su animación ya camina en círculo).
///   • La casa low poly (Static Soul Studio) se replica 3 veces en lotes libres junto a las calles, con
///     el frente hacia la calle, y el auto (Toyota Aqua) se estaciona a un lado de la primera.
/// Todo queda dentro de "Modelos nuevos"; volver a usar el menú lo reemplaza.
/// </summary>
public static class VecindarioModelosNuevos
{
    private const string NombreRaiz = "Modelos nuevos";
    private const float K = S.Escala;
    internal const float AlturaPersona = 1.7f;   // m humanos
    private const float AlturaPerro = 0.45f;
    internal const float LargoAuto = 4.05f;
    private const int CantidadCasas = 3;
    internal const float HolguraCalle = 3f;      // m humanos entre la orilla de la calle y el frente de la casa

    internal const string RutaCasa = "Assets/Static Soul Studio/Low Poly House - Sample/Built-in/Prefab/house1.prefab";
    internal const string RutaAuto = "Assets/toyota-aqua-2025/source/Toyota_Aqua_2025_Owner_Build_sketchfab.glb";
    private const string RutaPerro = "Assets/puppy_walking.glb";
    internal const string CarpetaPersonajes = S.Carpeta + "/Personajes";
    internal const string RutaAnimPerro = CarpetaPersonajes + "/Perrito_Caminar.anim";

    private enum Tipo { Camina, Trota, EnSuLugar }

    private struct Personaje
    {
        public string ruta, nombre;
        public Tipo tipo;
        public Personaje(string ruta, string nombre, Tipo tipo) { this.ruta = ruta; this.nombre = nombre; this.tipo = tipo; }
    }

    private static readonly Personaje[] Personajes =
    {
        new Personaje("Assets/Frieren_Walking.fbx", "NPC Frieren", Tipo.Camina),
        new Personaje("Assets/NPC_Walk.fbx", "NPC Paseando al perrito", Tipo.Camina),
        new Personaje("Assets/Jet_Jogging.fbx", "NPC Jet trotando", Tipo.Trota),
        new Personaje("Assets/NPC_Standing Greeting.fbx", "NPC Saludando", Tipo.EnSuLugar),
        new Personaje("Assets/NPC_Sitting.fbx", "NPC Sentado en la parada", Tipo.EnSuLugar),
        new Personaje("Assets/Panam_Walk In Circle.fbx", "NPC Panam dando vueltas", Tipo.EnSuLugar),
    };

    [MenuItem(S.Menu + "8. Agregar NPCs nuevos, casas, perrito y auto", priority = 8)]
    public static void Crear()
    {
        var avisos = new List<string>();
        var informe = new List<string>();

        // --- Configurar los personajes (Humanoid, animación en bucle) ---
        var controles = new Dictionary<string, AnimatorController>();
        try
        {
            for (int i = 0; i < Personajes.Length; i++)
            {
                EditorUtility.DisplayProgressBar("Vecindario VR", $"Configurando {Path.GetFileName(Personajes[i].ruta)}...",
                    i / (float)(Personajes.Length + 1));
                AnimatorController c = ConfigurarPersonaje(Personajes[i], avisos);
                if (c != null) controles[Personajes[i].ruta] = c;
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        Undo.SetCurrentGroupName("Modelos nuevos");
        int grupo = Undo.GetCurrentGroup();
        GameObject viejo = S.BuscarPorNombre(NombreRaiz);
        if (viejo != null) Undo.DestroyObjectImmediate(viejo);

        GameObject raiz = new GameObject(NombreRaiz);
        Undo.RegisterCreatedObjectUndo(raiz, "Crear modelos nuevos");
        Transform r = raiz.transform;

        List<Collider> temporales = S.CollidersTemporales();
        try
        {
            EditorUtility.DisplayProgressBar("Vecindario VR", "Buscando lugar para las casas y el auto...", 0.3f);
            ColocarCasasYAuto(r, avisos, informe);
            S.QuitarCollidersTemporales(temporales);
            temporales = S.CollidersTemporales(); // ahora también con las casas nuevas

            EditorUtility.DisplayProgressBar("Vecindario VR", "Colocando NPCs...", 0.7f);
            ColocarCaminantes(r, controles, avisos, informe);
            ColocarQuietos(r, controles, avisos, informe);
        }
        finally
        {
            S.QuitarCollidersTemporales(temporales);
            EditorUtility.ClearProgressBar();
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = raiz;

        string texto = string.Join("\n", informe) + (avisos.Count == 0 ? "" : "\n\nAVISOS:\n" + string.Join("\n", avisos));
        Debug.Log("[Vecindario VR] Modelos nuevos:\n" + texto);
        EditorUtility.DisplayDialog("Vecindario VR", texto + "\n\nGuarda la escena (Ctrl+S).", "OK");
    }

    // ------------------------------------------------------------------
    // Personajes
    // ------------------------------------------------------------------

    private static AnimatorController ConfigurarPersonaje(Personaje p, List<string> avisos)
    {
        if (!(AssetImporter.GetAtPath(p.ruta) is ModelImporter imp))
        {
            avisos.Add($"• No encontré {p.ruta}.");
            return null;
        }
        bool enSuLugar = p.tipo == Tipo.EnSuLugar;

        imp.importCameras = false;
        imp.importLights = false;
        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.importAnimation = true;
        ModelImporterClipAnimation[] clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
        foreach (ModelImporterClipAnimation c in clips)
        {
            c.loopTime = true;
            c.lockRootRotation = true;          // giro: se queda en la pose
            c.keepOriginalOrientation = true;
            c.lockRootHeightY = true;           // altura: tal cual (sentarse baja la cadera)
            c.keepOriginalPositionY = true;
            // Los que caminan por el circuito: el avance de la animación se descarta (la mueve NPCCaminante),
            // así no "patina" aunque la animación no sea "In Place". Los que se quedan en su lugar conservan
            // el movimiento de la animación (Panam camina en círculo).
            c.lockRootPositionXZ = enSuLugar;
            c.keepOriginalPositionXZ = true;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();

        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(p.ruta).OfType<Avatar>().FirstOrDefault();
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
            avisos.Add($"• {Path.GetFileName(p.ruta)}: Unity no pudo crear el esqueleto Humanoid.");

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(p.ruta).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
        if (clip == null)
        {
            avisos.Add($"• {Path.GetFileName(p.ruta)}: no trae animación.");
            return null;
        }
        return Controlador(Path.GetFileNameWithoutExtension(p.ruta), clip);
    }

    private static AnimatorController Controlador(string nombre, AnimationClip clip)
    {
        S.CrearCarpeta(CarpetaPersonajes);
        string ruta = $"{CarpetaPersonajes}/{nombre}.controller";
        // Si ya existe se actualiza en su lugar: borrarlo dejaría sin animación a los NPCs que ya lo usan.
        AnimatorController ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ruta);
        if (ctrl == null) return AnimatorController.CreateAnimatorControllerAtPathWithClip(ruta, clip);
        if (ctrl.layers.Length == 0) ctrl.AddLayer("Base Layer");
        AnimatorStateMachine sm = ctrl.layers[0].stateMachine;
        AnimatorState estado = sm.defaultState ?? sm.AddState(clip.name);
        estado.motion = clip;
        sm.defaultState = estado;
        EditorUtility.SetDirty(estado);
        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    /// <summary>NPC con el modelo como hijo, escalado a 'altura' y con los pies en el origen del NPC.</summary>
    internal static GameObject CrearPersona(Transform padre, string nombre, GameObject modelo, RuntimeAnimatorController ctrl,
        float altura, float giroModelo = 0f)
    {
        GameObject npc = new GameObject(nombre);
        npc.transform.SetParent(padre, false);
        npc.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        inst.transform.SetParent(npc.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(0f, giroModelo, 0f) * inst.transform.localRotation;
        VecindarioNPCs.QuitarExtras(inst);

        Bounds b = S.Limites(inst);
        if (b.size.y > 0.0001f) inst.transform.localScale *= altura / b.size.y;
        b = S.Limites(inst);
        inst.transform.localPosition = new Vector3(0f, -b.min.y, 0f);

        Animator an = inst.GetComponent<Animator>();
        if (an == null) an = inst.AddComponent<Animator>();
        an.runtimeAnimatorController = ctrl;
        an.applyRootMotion = false;
        an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        return npc;
    }

    private static void ColocarCaminantes(Transform r, Dictionary<string, AnimatorController> controles,
        List<string> avisos, List<string> informe)
    {
        // Mismo circuito que el NPC que ya camina (si existe); si no, se calcula.
        Vector3[] puntos = null;
        int baseIndice = 0;
        GameObject npcsViejos = S.BuscarPorNombre(VecindarioNPCs.NombreRaiz);
        NPCCaminante existente = npcsViejos != null ? npcsViejos.GetComponentInChildren<NPCCaminante>() : null;
        if (existente != null && existente.puntos != null && existente.puntos.Length > 3)
        {
            puntos = existente.puntos;
            baseIndice = existente.indiceInicial;
        }
        else
        {
            List<Vector3> ruta = VecindarioNPCs.Circuito(out string error);
            if (ruta == null)
            {
                avisos.Add("• No pude trazar el circuito por las calles: " + error);
                return;
            }
            puntos = ruta.ToArray();
        }

        Personaje[] caminantes = Personajes.Where(p => p.tipo != Tipo.EnSuLugar && controles.ContainsKey(p.ruta)).ToArray();
        int total = caminantes.Length + (existente != null ? 1 : 0);
        GameObject dueno = null;
        for (int k = 0; k < caminantes.Length; k++)
        {
            Personaje p = caminantes[k];
            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(p.ruta);
            GameObject npc = CrearPersona(r, p.nombre, modelo, controles[p.ruta], AlturaPersona * K);

            bool trota = p.tipo == Tipo.Trota;
            NPCCaminante cam = npc.AddComponent<NPCCaminante>();
            cam.puntos = trota ? Desplazar(puntos, -0.9f * K) : puntos; // el que trota va del lado de la calle
            cam.velocidad = (trota ? 2.6f : 1.3f) * K;
            cam.velocidadAnimacion = (trota ? 2.7f : 1.35f) * K;
            cam.indiceInicial = (baseIndice + (k + (existente != null ? 1 : 0)) * puntos.Length / total) % puntos.Length;
            int i0 = cam.indiceInicial;
            npc.transform.SetPositionAndRotation(cam.puntos[i0],
                Quaternion.LookRotation(S.Plano(cam.puntos[(i0 + 1) % puntos.Length] - cam.puntos[i0])));
            informe.Add($"• {p.nombre}: {(trota ? "trota" : "camina")} por el circuito de banquetas ({puntos.Length} puntos).");
            if (p.ruta == "Assets/NPC_Walk.fbx") dueno = npc;
        }

        // --- Perrito junto al paseante ---
        GameObject perro = CrearPerro(r, avisos);
        if (perro == null) return;
        ConfigurarPaseo(perro, dueno, puntos, baseIndice, informe);
    }

    internal static void ConfigurarPaseo(GameObject perro, GameObject dueno, Vector3[] puntos, int baseIndice, List<string> informe)
    {
        if (dueno != null)
        {
            MascotaSigue sigue = perro.AddComponent<MascotaSigue>();
            sigue.dueno = dueno.transform;
            sigue.desplazamiento = new Vector3(-0.7f * K, 0f, -0.2f * K);
            sigue.velocidadAnimacion = 1.2f * K;
            perro.transform.SetPositionAndRotation(dueno.transform.position + dueno.transform.right * -0.7f * K,
                dueno.transform.rotation);
            informe.Add("• Perrito: camina junto a \"NPC Paseando al perrito\".");
        }
        else if (puntos != null && puntos.Length > 1)
        {
            NPCCaminante cam = perro.AddComponent<NPCCaminante>();
            cam.puntos = puntos;
            cam.velocidad = 1.3f * K;
            cam.velocidadAnimacion = 1.2f * K;
            cam.indiceInicial = (baseIndice + puntos.Length / 2) % puntos.Length;
            perro.transform.position = puntos[cam.indiceInicial];
            informe.Add("• Perrito: camina solo por el circuito.");
        }
    }

    /// <summary>
    /// El perrito. Su pose "de reposo" en el .glb está rota (cabeza al suelo, patas hacia arriba): solo se ve bien
    /// cuando la animación mueve sus huesos. Por eso: se copia la animación de caminar con las rutas de los huesos
    /// comprobadas contra el modelo, se aplica su primer cuadro ya en el editor y con esa pose se mide su tamaño
    /// y hacia dónde mira.
    /// </summary>
    internal static GameObject CrearPerro(Transform padre, List<string> avisos)
    {
        GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(RutaPerro);
        if (modelo == null)
        {
            avisos.Add($"• No encontré {RutaPerro}.");
            return null;
        }
        AnimationClip[] clips = AssetDatabase.LoadAllAssetsAtPath(RutaPerro).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview__")).ToArray();
        AnimationClip original = clips.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("walk")) ?? clips.FirstOrDefault();

        GameObject perro = new GameObject("Perrito");
        perro.transform.SetParent(padre, false);
        perro.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        inst.transform.SetParent(perro.transform, false);
        inst.transform.localPosition = Vector3.zero;
        foreach (Animation a in inst.GetComponentsInChildren<Animation>(true)) Object.DestroyImmediate(a);

        AnimationClip caminar = null;
        if (original == null) avisos.Add("• El perrito no trae animación de caminar.");
        else
        {
            caminar = CopiarClip(original, inst.transform, RutaAnimPerro, out int bien, out int total);
            Debug.Log($"[Vecindario VR] Perrito: {bien} de {total} curvas de \"{original.name}\" encuentran su hueso.");
            if (bien < total) avisos.Add($"• Perrito: {total - bien} de {total} curvas de la animación no encuentran su hueso.");
            caminar.SampleAnimation(inst, 0f); // pose de caminar en lugar de la pose rota
        }

        Transform[] ts = inst.GetComponentsInChildren<Transform>(true);
        Transform cabeza = ts.FirstOrDefault(t => t.name == "Bip01_Head");
        Transform cadera = ts.FirstOrDefault(t => t.name == "Bip01_Pelvis");
        Transform[] pies = ts.Where(t => t.name.Contains("Toe") || t.name.EndsWith("_Foot") || t.name.EndsWith("_Hand") ||
                                         t.name.Contains("Finger")).ToArray();

        // Mirar hacia +Z.
        if (cabeza != null && cadera != null)
        {
            Vector3 f = cabeza.position - cadera.position;
            f.y = 0f;
            if (f.sqrMagnitude > 1e-8f)
                inst.transform.rotation = Quaternion.Euler(0f, Vector3.SignedAngle(f.normalized, Vector3.forward, Vector3.up), 0f) *
                                          inst.transform.rotation;
        }

        // Altura (de las patas a la cabeza) y patas en el suelo.
        if (cabeza != null && pies.Length > 0)
        {
            float suelo = pies.Min(t => t.position.y);
            float alto = cabeza.position.y - suelo;
            if (alto > 1e-5f) inst.transform.localScale *= AlturaPerro * K * 0.85f / alto;
            suelo = pies.Min(t => t.position.y);
            inst.transform.position -= Vector3.up * suelo;
        }
        else
        {
            Bounds b = S.Limites(inst);
            if (b.size.y > 1e-5f) inst.transform.localScale *= AlturaPerro * K / b.size.y;
            b = S.Limites(inst);
            inst.transform.position -= Vector3.up * b.min.y;
        }

        Animator an = inst.GetComponent<Animator>();
        if (an == null) an = inst.AddComponent<Animator>();
        an.avatar = null;
        an.runtimeAnimatorController = caminar != null ? Controlador("Perrito_Caminar", caminar) : null;
        an.applyRootMotion = false;
        an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        foreach (SkinnedMeshRenderer smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
        return perro;
    }

    /// <summary>
    /// Copia la animación a un .anim propio, en bucle, corrigiendo las rutas que no existan en el modelo
    /// (quitando o agregando los primeros niveles de la jerarquía hasta encontrar el hueso).
    /// </summary>
    private static AnimationClip CopiarClip(AnimationClip origen, Transform raiz, string ruta, out int bien, out int total)
    {
        S.CrearCarpeta(CarpetaPersonajes);
        var copia = new AnimationClip { name = Path.GetFileNameWithoutExtension(ruta), frameRate = origen.frameRate, legacy = false };
        bien = 0;
        total = 0;
        foreach (EditorCurveBinding b in AnimationUtility.GetCurveBindings(origen))
        {
            total++;
            string resuelta = ResolverRuta(raiz, b.path);
            if (resuelta != null) bien++;
            EditorCurveBinding nb = b;
            nb.path = resuelta ?? b.path;
            AnimationUtility.SetEditorCurve(copia, nb, AnimationUtility.GetEditorCurve(origen, b));
        }
        AnimationClipSettings st = AnimationUtility.GetAnimationClipSettings(copia);
        st.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(copia, st);
        copia.EnsureQuaternionContinuity();

        // Si ya existe se sobrescribe su contenido (sin borrarlo): los perritos que ya lo usan siguen animados.
        AnimationClip existente = AssetDatabase.LoadAssetAtPath<AnimationClip>(ruta);
        if (existente == null)
        {
            AssetDatabase.CreateAsset(copia, ruta);
            return copia;
        }
        EditorUtility.CopySerialized(copia, existente);
        existente.name = Path.GetFileNameWithoutExtension(ruta);
        EditorUtility.SetDirty(existente);
        Object.DestroyImmediate(copia);
        return existente;
    }

    private static string ResolverRuta(Transform raiz, string ruta)
    {
        if (string.IsNullOrEmpty(ruta) || raiz.Find(ruta) != null) return ruta;
        string[] partes = ruta.Split('/');
        for (int k = 1; k < partes.Length; k++)
        {
            string r = string.Join("/", partes.Skip(k));
            if (raiz.Find(r) != null) return r;
        }
        foreach (Transform hijo in raiz)
            if (hijo.Find(ruta) != null) return hijo.name + "/" + ruta;
        // Por nombre del último nivel, si es único.
        string ultimo = partes[partes.Length - 1];
        Transform[] iguales = raiz.GetComponentsInChildren<Transform>(true).Where(t => t.name == ultimo).ToArray();
        return iguales.Length == 1 ? AnimationUtility.CalculateTransformPath(iguales[0], raiz) : null;
    }

    /// <summary>Copia del circuito desplazada a la derecha (positivo) o izquierda (negativo) de la dirección de avance.</summary>
    internal static Vector3[] Desplazar(Vector3[] pts, float lado)
    {
        var res = new Vector3[pts.Length];
        for (int i = 0; i < pts.Length; i++)
        {
            Vector3 dir = S.Plano(pts[(i + 1) % pts.Length] - pts[(i - 1 + pts.Length) % pts.Length]);
            res[i] = pts[i] + new Vector3(dir.z, 0f, -dir.x) * lado;
        }
        return res;
    }

    private static void ColocarQuietos(Transform r, Dictionary<string, AnimatorController> controles,
        List<string> avisos, List<string> informe)
    {
        var calles = new CaminoPorCalles(2f * K);
        var vacio = new HashSet<Collider>();
        bool Libre(Vector3 p, float mitad) =>
            !calles.EsCalle(p) && S.Despejado(p, new Vector3(mitad, 0.9f * K, mitad), Quaternion.identity, vacio);

        GameObject Persona(string ruta)
        {
            Personaje p = Personajes.First(x => x.ruta == ruta);
            if (!controles.ContainsKey(ruta)) return null;
            return CrearPersona(r, p.nombre, AssetDatabase.LoadAssetAtPath<GameObject>(ruta), controles[ruta], AlturaPersona * K);
        }

        // --- Saludando frente a la salida de la casa donde empieza el jugador ---
        GameObject saluda = Persona("Assets/NPC_Standing Greeting.fbx");
        if (saluda != null)
        {
            GameObject salida = S.BuscarPorNombre("Salida casa");
            GameObject interior = S.BuscarPorNombre("Interior casa");
            Transform est0 = Object.FindObjectsByType<Estacion>(FindObjectsSortMode.None).OrderBy(e => e.numero)
                .Select(e => e.transform).FirstOrDefault();
            Vector3 origen = salida != null ? salida.transform.position : est0 != null ? est0.position : Vector3.zero;
            Vector3 dir = salida != null && interior != null
                ? S.Plano(salida.transform.position - interior.transform.position)
                : Vector3.forward;
            Vector3 lado = new Vector3(dir.z, 0f, -dir.x);
            bool puesto = false;
            foreach (float d in new[] { 5f, 7f, 4f, 9f, 12f })
            {
                foreach (float l in new[] { 2.5f, -2.5f, 4f, -4f, 0f })
                {
                    Vector3 q = origen + dir * d * K + lado * l * K;
                    q.y = S.Suelo(q);
                    if (!Libre(q, 0.5f * K)) continue;
                    saluda.transform.SetPositionAndRotation(q, Quaternion.LookRotation(S.Plano(origen - q)));
                    puesto = true;
                    break;
                }
                if (puesto) break;
            }
            if (!puesto)
            {
                Vector3 q = origen + dir * 5f * K;
                q.y = S.Suelo(q);
                saluda.transform.SetPositionAndRotation(q, Quaternion.LookRotation(-dir));
                avisos.Add("• NPC Saludando: no encontré un lugar despejado frente a la casa; revisa que no choque con algo.");
            }
            informe.Add($"• NPC Saludando: frente a la salida de la casa del jugador {(salida == null ? "(no encontré \"Salida casa\")" : "")}.");
        }

        // --- Sentado en la banca de la parada del eco-bus ---
        GameObject sentado = Persona("Assets/NPC_Sitting.fbx");
        if (sentado != null)
        {
            GameObject banca = S.BuscarPorNombre("Banca");
            if (banca != null)
            {
                Transform b = banca.transform;
                Vector3 adelante = S.Plano(b.forward);
                Vector3 q = b.position - Vector3.up * 0.45f * K + adelante * 0.05f * K + b.right * 0.5f * K;
                sentado.transform.SetPositionAndRotation(q, Quaternion.LookRotation(adelante));
                informe.Add("• NPC Sentado: en la banca de la parada del eco-bus, esperando el autobús.");
            }
            else
            {
                Vector3 q = saluda != null ? saluda.transform.position + saluda.transform.right * 3f * K : Vector3.zero;
                sentado.transform.position = q;
                avisos.Add("• NPC Sentado: no encontré la banca de la parada del eco-bus; quedó junto al que saluda (muévelo a una banca).");
            }
        }

        // --- Panam: da vueltas en un lugar despejado cerca del parque ---
        GameObject panam = Persona("Assets/Panam_Walk In Circle.fbx");
        if (panam != null)
        {
            Estacion parque = Object.FindObjectsByType<Estacion>(FindObjectsSortMode.None).FirstOrDefault(e => e.numero == 6);
            Vector3 centro = parque != null ? parque.transform.position : CentroPueblo();
            List<(Vector3 p, float r)> evitar = PuntosAEvitar(null);
            bool puesto = false;
            for (float d = 10f; d <= 40f && !puesto; d += 4f)
            {
                for (int a = 0; a < 16 && !puesto; a++)
                {
                    Vector3 q = centro + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * d * K;
                    q.y = S.Suelo(q);
                    if (!Libre(q, 5f * K) || evitar.Any(e => Plana(e.p - q) < 5f * K + e.r)) continue;
                    if (Enumerable.Range(0, 8).Any(i => calles.EsCalle(q + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 5f * K)))
                        continue;
                    panam.transform.SetPositionAndRotation(q, Quaternion.Euler(0f, a * 22.5f, 0f));
                    puesto = true;
                }
            }
            if (!puesto)
            {
                panam.transform.position = centro + Vector3.forward * 10f * K;
                avisos.Add("• NPC Panam: no encontré un claro cerca del parque; revisa que no atraviese algo al dar vueltas.");
            }
            informe.Add("• NPC Panam: da vueltas en un claro cerca del parque.");
        }
    }

    // ------------------------------------------------------------------
    // Casas y auto
    // ------------------------------------------------------------------

    private static void ColocarCasasYAuto(Transform r, List<string> avisos, List<string> informe)
    {
        GameObject prefabCasa = AssetDatabase.LoadAssetAtPath<GameObject>(RutaCasa);
        if (prefabCasa == null)
        {
            avisos.Add($"• No encontré la casa ({RutaCasa}).");
            return;
        }
        List<Transform> casas = S.TodosLosObjetos().Where(t => t.gameObject.activeInHierarchy && S.EsCasa(t)).ToList();
        if (casas.Count == 0)
        {
            avisos.Add("• No encontré las casas del vecindario (House1, House2...) para tomar su tamaño.");
            return;
        }
        var calles = new CaminoPorCalles(2f * K);
        if (calles.CantidadSuperficies == 0)
        {
            avisos.Add("• No encontré las calles (\"Road Network\") para alinear las casas.");
            return;
        }

        // Tamaño: la misma altura que la casa mediana del vecindario.
        List<Bounds> lim = casas.Select(c => S.Limites(c.gameObject)).ToList();
        float alturaMediana = lim.Select(b => b.size.y).OrderBy(h => h).ElementAt(lim.Count / 2);
        float alturaPueblo = casas.Select(c => S.AlturaTerreno(c.position)).Where(h => !float.IsNaN(h))
            .DefaultIfEmpty(casas[0].position.y).OrderBy(h => h).ElementAt(casas.Count / 2);
        Vector3 centro = CentroPueblo();
        float radioPueblo = lim.Max(b => Plana(b.center - centro)) + 15f * K;
        int siguienteNumero = casas.Select(c => int.Parse(System.Text.RegularExpressions.Regex.Match(c.name, @"\d+").Value))
            .DefaultIfEmpty(0).Max() + 1;

        // Auto, armado primero para conocer su tamaño y dejarle espacio junto a la casa.
        GameObject modeloAuto = AssetDatabase.LoadAssetAtPath<GameObject>(RutaAuto);
        GameObject auto = null;
        Vector3 tamAuto = Vector3.zero;
        if (modeloAuto != null)
        {
            GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modeloAuto);
            Bounds b0 = S.Limites(inst);
            float giro = b0.size.x > b0.size.z ? 90f : 0f; // que lo largo quede en Z
            auto = Envolver("Auto", r, inst, giro, b => LargoAuto * K / Mathf.Max(b.size.x, b.size.z));
            tamAuto = S.Limites(auto).size;
            QuitarColliders(auto);
            Bounds ba = S.Limites(auto);
            BoxCollider box = auto.AddComponent<BoxCollider>();
            box.center = ba.center;
            box.size = ba.size;
            Estatico(auto);
            auto.SetActive(false); // que no estorbe mientras se buscan los lotes
        }
        else avisos.Add($"• No encontré el auto ({RutaAuto}).");

        // Una casa de muestra para medirla.
        GameObject muestra = NuevaCasa(r, prefabCasa, alturaMediana, "temp");
        Bounds bc = S.Limites(muestra);
        float mitadAncho = bc.size.x * 0.5f, mitadFondo = bc.size.z * 0.5f, alto = bc.size.y;
        Object.DestroyImmediate(muestra);

        float margenLado = auto != null ? tamAuto.x + 2f * K : 1f * K;
        List<(Vector3 p, float r)> evitar = PuntosAEvitar(null);
        var vacio = new HashSet<Collider>();

        // Candidatos: a los dos lados de cada tramo de calle, con el frente de la casa hacia la calle.
        var candidatos = new List<(Vector3 c, Quaternion rot, float puntaje)>();
        float paso = 5f * K;
        for (float x = centro.x - radioPueblo; x <= centro.x + radioPueblo; x += paso)
        {
            for (float z = centro.z - radioPueblo; z <= centro.z + radioPueblo; z += paso)
            {
                Vector3 p = new Vector3(x, 0f, z);
                if (Plana(p - centro) > radioPueblo || !calles.EsCalle(p)) continue;
                p.y = calles.AlturaEn(p);
                Vector3 dir = calles.Direccion(p);
                calles.Bordes(p, dir, out float izq, out float der, 25f * K);
                Vector3 derecha = new Vector3(dir.z, 0f, -dir.x);
                foreach (int s in new[] { 1, -1 })
                {
                    Vector3 hacia = derecha * s; // de la calle hacia la casa
                    Vector3 c = p + hacia * ((s > 0 ? der : izq) + HolguraCalle * K + mitadFondo);
                    if (Plana(c - centro) > radioPueblo) continue;
                    Quaternion rot = Quaternion.LookRotation(hacia); // el frente (-Z local) mira a la calle
                    if (!LoteLibre(calles, c, rot, new Vector2(mitadAncho + margenLado, mitadFondo + 1f * K), alto,
                            alturaPueblo, evitar, vacio))
                        continue;
                    candidatos.Add((c, rot, Plana(c - centro)));
                }
            }
        }

        var elegidos = new List<(Vector3 c, Quaternion rot)>();
        float separacion = 2f * Mathf.Max(mitadAncho + margenLado, mitadFondo) + 20f * K;
        foreach (var cand in candidatos.OrderBy(c => c.puntaje))
        {
            if (elegidos.Count >= CantidadCasas) break;
            if (elegidos.Any(e => Plana(e.c - cand.c) < separacion)) continue;
            elegidos.Add((cand.c, cand.rot));
        }
        if (elegidos.Count < CantidadCasas)
            avisos.Add($"• Solo encontré lugar libre para {elegidos.Count} casa(s) nueva(s) junto a las calles.");

        var nuevas = new List<GameObject>();
        foreach (var e in elegidos)
        {
            GameObject casa = NuevaCasa(r, prefabCasa, alturaMediana, $"House{siguienteNumero++}");
            float suelo = AlturaMinima(e.c, e.rot, mitadAncho, mitadFondo);
            casa.transform.SetPositionAndRotation(new Vector3(e.c.x, suelo, e.c.z), e.rot);
            nuevas.Add(casa);
            informe.Add($"• {casa.name}: casa nueva en ({e.c.x:0}, {e.c.z:0}), con el frente hacia la calle.");
        }
        Physics.SyncTransforms();

        // --- Auto a un lado de una casa nueva, con el frente hacia la calle ---
        if (auto == null) return;
        auto.SetActive(true);
        bool estacionado = false;
        foreach (GameObject casa in nuevas)
        {
            Vector3 hc = casa.transform.position;
            Vector3 derecha = casa.transform.right;
            Vector3 aCalle = -casa.transform.forward;
            foreach (int s in new[] { 1, -1 })
            {
                Vector3 c = hc + derecha * s * (mitadAncho + 1.2f * K + tamAuto.x * 0.5f) +
                            aCalle * (mitadFondo - tamAuto.z * 0.5f + 0.5f * K);
                Quaternion rot = Quaternion.LookRotation(aCalle);
                c.y = S.AlturaTerreno(c);
                if (float.IsNaN(c.y)) c.y = S.Suelo(c);
                if (calles.EsCalle(c) || !S.Despejado(c, new Vector3(tamAuto.x * 0.5f, tamAuto.y * 0.5f, tamAuto.z * 0.5f), rot, vacio))
                    continue;
                auto.transform.SetPositionAndRotation(new Vector3(c.x, AlturaMinima(c, rot, tamAuto.x * 0.5f, tamAuto.z * 0.5f), c.z), rot);
                informe.Add($"• Auto: estacionado a un lado de {casa.name}.");
                estacionado = true;
                break;
            }
            if (estacionado) break;
        }
        if (!estacionado)
        {
            if (nuevas.Count > 0)
            {
                Transform t = nuevas[0].transform;
                Vector3 c = t.position + t.right * (mitadAncho + 1.2f * K + tamAuto.x * 0.5f);
                auto.transform.SetPositionAndRotation(new Vector3(c.x, S.Suelo(c), c.z), Quaternion.LookRotation(-t.forward));
                avisos.Add($"• Auto: lo puse junto a {nuevas[0].name}, pero algo estorba ahí; revísalo.");
            }
            else
            {
                Object.DestroyImmediate(auto);
                avisos.Add("• Auto: no lo coloqué porque no hubo casas nuevas.");
            }
        }
    }

    internal static GameObject NuevaCasa(Transform padre, GameObject prefab, float altura, string nombre)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        GameObject casa = Envolver(nombre, padre, inst, 0f, b => altura / Mathf.Max(0.0001f, b.size.y));
        QuitarColliders(casa);
        foreach (MeshFilter mf in casa.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        Estatico(casa);
        return casa;
    }

    /// <summary>
    /// Mete 'inst' dentro de un objeto nuevo cuyo origen es el centro de su base, girado 'giro' grados y
    /// escalado según 'escala'. Se arma en el origen del mundo.
    /// </summary>
    internal static GameObject Envolver(string nombre, Transform padre, GameObject inst, float giro, System.Func<Bounds, float> escala)
    {
        GameObject envoltura = new GameObject(nombre);
        envoltura.transform.SetParent(padre, false);
        envoltura.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        envoltura.transform.localScale = Vector3.one;

        inst.transform.SetParent(envoltura.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.Euler(0f, giro, 0f) * inst.transform.localRotation;
        inst.transform.localScale *= escala(S.Limites(inst));
        Bounds b = S.Limites(inst);
        inst.transform.localPosition -= new Vector3(b.center.x, b.min.y, b.center.z);
        return envoltura;
    }

    internal static void QuitarColliders(GameObject go)
    {
        foreach (Collider c in go.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
    }

    internal static void Estatico(GameObject go)
    {
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, StaticEditorFlags.BatchingStatic);
    }

    internal static bool LoteLibre(CaminoPorCalles calles, Vector3 c, Quaternion rot, Vector2 mitad, float alto,
        float alturaPueblo, List<(Vector3 p, float r)> evitar, HashSet<Collider> vacio)
    {
        Quaternion inv = Quaternion.Inverse(rot);
        foreach (var e in evitar)
        {
            Vector3 l = inv * (e.p - c);
            if (Mathf.Abs(l.x) < mitad.x + e.r && Mathf.Abs(l.z) < mitad.y + e.r) return false;
        }
        for (int i = -3; i <= 3; i++)
            for (int j = -3; j <= 3; j++)
                if (calles.EsCalle(c + rot * new Vector3(mitad.x * i / 3f, 0f, mitad.y * j / 3f))) return false;
        if (!S.TerrenoParejo(c, new Vector3(mitad.x, 0f, mitad.y), rot, alturaPueblo, 0.6f * K)) return false;
        float h = S.AlturaTerreno(c);
        if (float.IsNaN(h)) return false;
        return S.Despejado(new Vector3(c.x, h, c.z), new Vector3(mitad.x, alto * 0.5f, mitad.y), rot, vacio);
    }

    /// <summary>Altura más baja del terreno bajo el rectángulo (para que no quede flotando en una pendiente).</summary>
    internal static float AlturaMinima(Vector3 c, Quaternion rot, float mx, float mz)
    {
        float min = float.PositiveInfinity;
        for (int i = -2; i <= 2; i++)
            for (int j = -2; j <= 2; j++)
            {
                float h = S.AlturaTerreno(c + rot * new Vector3(mx * i * 0.5f, 0f, mz * j * 0.5f));
                if (!float.IsNaN(h)) min = Mathf.Min(min, h);
            }
        return float.IsPositiveInfinity(min) ? S.Suelo(c) : min;
    }

    // ------------------------------------------------------------------
    // Utilidades
    // ------------------------------------------------------------------

    internal static Vector3 CentroPueblo()
    {
        List<Transform> casas = S.TodosLosObjetos().Where(t => t.gameObject.activeInHierarchy && S.EsCasa(t)).ToList();
        if (casas.Count == 0) return Vector3.zero;
        Vector3 s = Vector3.zero;
        foreach (Transform t in casas) s += S.Limites(t.gameObject).center;
        return s / casas.Count;
    }

    /// <summary>
    /// Lugares que deben quedar despejados: estaciones del recorrido, el camino de flechas entre ellas,
    /// la casa donde empieza el jugador y el circuito de los NPCs.
    /// </summary>
    internal static List<(Vector3 p, float r)> PuntosAEvitar(Vector3[] circuito)
    {
        var lista = new List<(Vector3, float)>();
        foreach (Estacion e in Object.FindObjectsByType<Estacion>(FindObjectsSortMode.None))
        {
            lista.Add((e.transform.position, 10f * K));
            if (e.caminoDesdeAnterior == null) continue;
            Transform anterior = null;
            foreach (Transform t in e.caminoDesdeAnterior)
            {
                if (t == null) continue;
                if (anterior != null)
                {
                    float d = Plana(t.position - anterior.position);
                    int n = Mathf.CeilToInt(d / (2f * K));
                    for (int i = 1; i < n; i++)
                        lista.Add((Vector3.Lerp(anterior.position, t.position, i / (float)n), 2f * K));
                }
                lista.Add((t.position, 2f * K));
                anterior = t;
            }
        }
        foreach (string n in new[] { "Interior casa", "Salida casa", "Casa_incio" })
        {
            GameObject g = S.BuscarPorNombre(n);
            if (g != null) lista.Add((g.transform.position, 6f * K));
        }
        GameObject npcs = S.BuscarPorNombre(VecindarioNPCs.NombreRaiz);
        NPCCaminante cam = npcs != null ? npcs.GetComponentInChildren<NPCCaminante>() : null;
        Vector3[] pts = circuito ?? cam?.puntos;
        if (pts != null)
            foreach (Vector3 p in pts) lista.Add((p, 0.8f * K));
        return lista;
    }

    internal static float Plana(Vector3 v) => new Vector2(v.x, v.z).magnitude;
}
