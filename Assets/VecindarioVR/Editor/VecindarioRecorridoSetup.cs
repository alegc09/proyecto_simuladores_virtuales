using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using S = VecindarioVRSetup;
using Debug = UnityEngine.Debug;

/// <summary>
/// Menú "Vecindario VR > 3. Crear recorrido ecológico": crea el sistema de Axo (narrador, HUD,
/// guía del camino, gestor) y las 9 estaciones (0 = Bienvenida, 1-8), cada una con su letrero y su actividad.
/// Cada estación es un objeto escalado ×Escala: adentro todo se mide en metros "humanos".
/// </summary>
public static class VecindarioRecorridoSetup
{
    internal const string NombreRecorrido = "Recorrido Ecologico";
    private const float K = S.Escala;

    /// <summary>Distancia ideal (m humanos) entre estaciones seguidas.</summary>
    private const float DistanciaIdeal = 19f;

    /// <summary>Medio tamaño (m humanos) del cuadro libre que necesita una estación alrededor de su centro.</summary>
    private static readonly Vector3 MitadEstacion = new Vector3(4.8f, 1.2f, 4.8f);

    /// <summary>Distancia (m humanos) del origen de la estación al centro de su actividad.</summary>
    private const float AdelanteCentro = 3.5f;

    private const string RutaArbol = "Assets/Realistic Tree/Prefabs/URP/Birch/Birch 1.prefab";
    private const string RutaPerro = "Assets/Bublisher/3D Stylized Animated Dogs Kit/Prefabs/corgi.prefab";
    private const string RutaCamion = "Assets/Garbage_Truck/Prefab/Garbage_truck_no_damage.prefab";

    private static Material mPoste, mTablero, mMesa, mPedestal, mMadera, mTierra, mTierraOscura, mComposta,
        mMetal, mBotonRojo, mBotonAmarillo, mFocoOn, mFocoOff, mTambo, mAguaNivel, mPlataforma, mVerde,
        mCaca, mVidrio, mParticulaAgua, mRespaldo;

    private static Dictionary<Vector2Int, List<Vector3>> arboles;
    private const float CeldaArboles = 20f;

    [MenuItem(S.Menu + "3. Crear recorrido ecológico (estaciones)", priority = 3)]
    public static void CrearRecorrido()
    {
        List<Collider> temporales = S.CollidersTemporales();
        try { CrearRecorridoInterno(); }
        finally
        {
            S.QuitarCollidersTemporales(temporales);
            EditorUtility.ClearProgressBar();
        }
    }

    private static void CrearRecorridoInterno()
    {
        GameObject zona = S.BuscarPorNombre(S.NombreZona);
        if (zona == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "Primero usa 'Vecindario VR > 2. Crear mecánicas VR en la escena abierta'. " +
                "La estación 0 (Bienvenida) usa la lata y la pelota de esa zona.", "OK");
            return;
        }
        if (zona.transform.lossyScale.x < K * 0.9f)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "La 'Zona Practicas VR' es de la versión anterior (sin escala). Vuelve a ejecutar primero " +
                "'Vecindario VR > 2. Crear mecánicas VR' (elige Reemplazar) y después este menú.", "OK");
            return;
        }

        GuionAxo.Cargar(true);
        if (GuionAxo.Datos.estaciones.Length == 0)
        {
            EditorUtility.DisplayDialog("Vecindario VR", "El guion de Axo está vacío o no se pudo leer.", "OK");
            return;
        }

        GameObject viejo = S.BuscarPorNombre(NombreRecorrido);
        if (viejo != null && !EditorUtility.DisplayDialog("Vecindario VR",
                $"Ya existe '{NombreRecorrido}'. ¿Reemplazarlo? (Se perderán los cambios que hayas hecho a mano en las estaciones)",
                "Reemplazar", "Cancelar"))
            return;

        Undo.SetCurrentGroupName("Crear recorrido ecológico");
        int grupo = Undo.GetCurrentGroup();
        if (viejo != null) Undo.DestroyObjectImmediate(viejo);
        Physics.SyncTransforms();

        CrearMateriales();
        arboles = ArbolesDelTerreno();

        // --- Sistema de Axo ---
        GameObject raiz = new GameObject(NombreRecorrido);
        Undo.RegisterCreatedObjectUndo(raiz, "Crear recorrido");

        GameObject sistema = S.Grupo("Sistema Axo", raiz.transform);
        AudioSource voz = sistema.AddComponent<AudioSource>();
        voz.playOnAwake = false;
        voz.spatialBlend = 0f;
        sistema.AddComponent<NarradorAxo>();
        HUDAxo hud = sistema.AddComponent<HUDAxo>();
        hud.materialBrujula = S.Mat("VR_Faro", new Color(1f, 0.82f, 0.1f), 0.5f, true);
        GuiaCamino guia = sistema.AddComponent<GuiaCamino>();
        guia.materialFlechas = S.Mat("VR_FlechaCamino", new Color(0.2f, 1f, 0.45f), 0.5f, true);
        guia.materialFaro = hud.materialBrujula;
        guia.separacion = 2.5f * K;
        guia.tamano = 0.8f * K;
        guia.distanciaInicio = 2.5f * K;
        guia.tamanoFaro = 1.4f * K;
        guia.grosorHaz = 0.1f * K;
        GestorRecorrido gestor = sistema.AddComponent<GestorRecorrido>();

        var estaciones = new List<Estacion>();
        var ocupadas = new List<Vector3>();
        var ignorar = new HashSet<Collider>(zona.GetComponentsInChildren<Collider>(true));
        Transform zt = zona.transform;

        // --- Estación 0: Bienvenida (la zona de prácticas) ---
        GameObject e0 = new GameObject("Estacion 0 - Bienvenida");
        e0.transform.SetParent(raiz.transform, false);
        e0.transform.SetPositionAndRotation(zt.position, zt.rotation);
        Estacion est0 = e0.AddComponent<Estacion>();
        est0.numero = 0;
        est0.radioLlegada = 7f * K;
        est0.alturaFaro = 3.5f * K;

        ActividadBienvenida bienvenida = e0.AddComponent<ActividadBienvenida>();
        bienvenida.estacion = est0;
        bienvenida.lata = BuscarAgarrable(zt, "Lata");
        bienvenida.pelota = BuscarAgarrable(zt, "Pelota");
        bienvenida.distanciaLanzamiento = 1.5f * K;
        if (bienvenida.lata == null || bienvenida.pelota == null)
            Debug.LogWarning("[Vecindario VR] No encontré la Lata o la Pelota en la zona de prácticas.");

        CrearLetrero(zt, S.EnSuelo(zt, new Vector3(3.4f, 0f, 0.6f)), zt.rotation * Quaternion.Euler(0f, -25f, 0f), 0,
            mPoste, mTablero);
        estaciones.Add(est0);
        ocupadas.Add(zt.position);

        // --- Estaciones 1..8 en un circuito alrededor de la bienvenida ---
        int maximo = 0;
        foreach (EstacionGuion eg in GuionAxo.Datos.estaciones) maximo = Mathf.Max(maximo, eg.numero);

        // Lugares posibles: terreno plano a la altura del pueblo, sin casas, objetos ni árboles.
        float alturaPueblo = S.AlturaTerreno(zt.position);
        if (float.IsNaN(alturaPueblo)) alturaPueblo = zt.position.y;
        EditorUtility.DisplayProgressBar("Vecindario VR", "Buscando lugares planos y despejados en el pueblo...", 0.3f);
        List<Vector3> candidatos;
        try { candidatos = Candidatos(alturaPueblo, ignorar); }
        finally { EditorUtility.ClearProgressBar(); }
        Debug.Log($"[Vecindario VR] Lugares posibles para estaciones: {candidatos.Count}");

        // Las estaciones se reparten junto a las casas, en el orden en que se recorren desde la bienvenida.
        List<Bounds> casas = CasasEnOrden(zt.position);
        Debug.Log($"[Vecindario VR] Casas encontradas para el recorrido: {casas.Count}");

        Vector3 anterior = zt.position;
        int sinLugar = 0;
        var nombresSinLugar = new List<string>();
        for (int n = 1; n <= maximo; n++)
        {
            EstacionGuion datos = GuionAxo.Estacion(n);
            if (datos == null) continue;

            Physics.SyncTransforms();
            Vector3 pos;
            Quaternion rot;
            bool hayLugar = n - 1 < casas.Count
                ? ElegirJuntoACasa(candidatos, casas[n - 1], anterior, ocupadas, ignorar, out Vector3 centro,
                    n == 7 ? (System.Func<Vector3, bool>)(c => S.Despejado(c, new Vector3(8f, 1.2f, 8f) * K,
                        Quaternion.identity, ignorar)) : null)
                : ElegirLugar(candidatos, anterior, zt.position, ocupadas, ignorar, out centro);
            if (hayLugar)
            {
                Vector3 adelante = S.Plano(centro - anterior);
                rot = Quaternion.LookRotation(adelante);
                pos = centro - adelante * AdelanteCentro * K;
                pos.y = S.Suelo(pos);
                ocupadas.Add(centro);
                Debug.Log($"[Vecindario VR] Estación {n} en {pos}" +
                          (n - 1 < casas.Count ? $", junto a la casa con centro {casas[n - 1].center}" : ""));
            }
            else
            {
                sinLugar++;
                nombresSinLugar.Add($"{n} ({datos.titulo})");
                Vector3 dir = Quaternion.Euler(0f, 45f * n, 0f) * S.Plano(zt.forward);
                pos = anterior + dir * DistanciaIdeal * K;
                pos.y = S.Suelo(pos);
                rot = Quaternion.LookRotation(dir);
                ocupadas.Add(pos + dir * AdelanteCentro * K);
            }

            GameObject go = new GameObject($"Estacion {n} - {datos.titulo}");
            go.transform.SetParent(raiz.transform, false);
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = Vector3.one * K;

            Estacion est = go.AddComponent<Estacion>();
            est.numero = n;
            est.radioLlegada = 5f * K;
            est.alturaFaro = 4.5f * K;

            CrearLetrero(go.transform, P(go.transform, -3.4f, 0f, 0.6f), rot * Quaternion.Euler(0f, 25f, 0f), n,
                mPoste, mTablero);

            switch (n)
            {
                case 1: Separacion(go.transform, est); break;
                case 2: Composta(go.transform, est); break;
                case 3: Arbol(go.transform, est); break;
                case 4: Energia(go.transform, est); break;
                case 5: Agua(go.transform, est); break;
                case 6: Parque(go.transform, est); break;
                case 7: Camion(go.transform, est); break;
                case 8: EcoBus(go.transform, est, raiz.transform, zt); break;
            }

            estaciones.Add(est);
            anterior = pos;
        }

        // La plataforma verde de la zona lleva a la estación 1 (y solo funciona cuando toca ir allá).
        Estacion est1 = estaciones.Find(e => e.numero == 1);
        if (est1 != null) ConectarTeleportInicial(zt, est1);

        gestor.estaciones = estaciones;
        int sinCamino = TrazarCaminos(raiz.transform, zt, estaciones, alturaPueblo);

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        Selection.activeGameObject = raiz;
        if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();

        bool hayVoces = GuionAxo.Clip(GuionAxo.Id(0, "intro", 0)) != null;
        EditorUtility.DisplayDialog("Vecindario VR",
            $"Listo: se crearon {estaciones.Count} estaciones (0 = Bienvenida), cada una con su actividad.\n\n" +
            "• En Play, la tecla F2 completa la estación actual (solo en el editor, para probar).\n" +
            "• Puedes mover o girar cualquier estación completa (objeto 'Estacion N'): las flechas se recalculan solas.\n" +
            (hayVoces ? "" : "\nAVISO: no encontré los audios de Axo. Usa 'Vecindario VR > Generar voces de Axo'.\n") +
            (sinLugar == 0 ? "" : "\nAVISO: estas estaciones no encontraron un espacio totalmente libre; revisa que no choquen " +
                                  "con casas o árboles y muévelas si hace falta: " + string.Join(", ", nombresSinLugar) + ".\n") +
            (sinCamino == 0 ? "" : $"\nAVISO: {sinCamino} tramo(s) no encontraron un camino que rodee los obstáculos; " +
                                   "sus flechas van en línea recta.\n") +
            "\nGuarda la escena (Ctrl+S) y presiona Play.",
            "OK");
    }

    // ------------------------------------------------------------------
    // Actividades
    // ------------------------------------------------------------------

    /// <summary>1 · Separación de residuos: 6 residuos en la mesa, 4 botes de colores.</summary>
    private static void Separacion(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Separar residuos", t);
        var botes = new (string color, string texto, string hex, TipoResiduo tipo)[]
        {
            ("green", "Orgánicos", "#7CFF7C", TipoResiduo.Organico),
            ("blue", "Papel y\ncartón", "#7CC8FF", TipoResiduo.PapelCarton),
            ("yellow", "Plásticos\ny latas", "#FFE14D", TipoResiduo.PlasticoLata),
            ("red", "Vidrio", "#FF7C7C", TipoResiduo.Vidrio),
        };
        float[] xs = { -1.95f, -0.65f, 0.65f, 1.95f };
        var receptores = new List<Receptor>();
        for (int i = 0; i < botes.Length; i++)
        {
            Vector3 pb = P(t, xs[i], 0f, 4.4f);
            GameObject bote = S.Modelo(S.RutaHash + $"Recycle bin/Recycle 1 bin {botes[i].color}.prefab",
                "Bote " + botes[i].texto.Replace("\n", " "), 1.1f * K, false, PrimitiveType.Cylinder, mRespaldo,
                g.transform, pb, t.rotation, out _);
            float tope = S.Limites(bote).max.y;
            Receptor r = CrearReceptor(g.transform, "Receptor " + botes[i].tipo, new Vector3(pb.x, tope + 0.3f * K, pb.z),
                t.rotation, new Vector3(0.85f, 0.8f, 0.85f), est, botes[i].tipo);
            receptores.Add(r);
            S.Etiqueta(g.transform, $"<color={botes[i].hex}><b>{botes[i].texto}</b></color>",
                new Vector3(pb.x, tope + 0.75f * K, pb.z), t.rotation);
        }

        float mesa = Mesa(g.transform, t, 0f, 2.0f, 3.2f, 0.8f);
        var items = new (string ruta, string nombre, float tam, TipoResiduo tipo)[]
        {
            ("Garbage/Froots/Orange.prefab", "Naranja", 0.1f, TipoResiduo.Organico),
            ("Garbage/Froots/Orange mold.prefab", "Naranja podrida", 0.1f, TipoResiduo.Organico),
            ("Garbage/Pizza box/Pizza box crumple 1.prefab", "Caja de pizza", 0.32f, TipoResiduo.PapelCarton),
            ("Garbage/Canned/Soda/Soda can 1 red.prefab", "Lata", 0.13f, TipoResiduo.PlasticoLata),
            ("Garbage/Bottles/2/Bottle 2.prefab", "Botella de plástico", 0.25f, TipoResiduo.PlasticoLata),
            ("Garbage/Bottles/1/Bottle 1 green glass.prefab", "Botella de vidrio", 0.28f, TipoResiduo.Vidrio),
        };
        var requeridos = new List<Residuo>();
        for (int i = 0; i < items.Length; i++)
        {
            Vector3 p = P(t, -1.25f + i * 0.5f, 0f, 2.0f);
            p.y = mesa;
            requeridos.Add(CrearResiduo(g.transform, t, S.RutaHash + items[i].ruta, items[i].nombre, items[i].tam,
                p, items[i].tipo));
        }

        ActividadEntrega act = g.AddComponent<ActividadEntrega>();
        act.estacion = est;
        act.receptores = receptores.ToArray();
        act.requeridos = requeridos.ToArray();
        act.etiqueta = "Residuos separados";
    }

    /// <summary>2 · Composta: echar los restos orgánicos a la compostera (la botella es una trampa).</summary>
    private static void Composta(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Composta", t);
        const float cz = 4.3f, lado = 1.2f, alto = 0.8f, grueso = 0.06f;
        Caja(g.transform, t, "Fondo", 0f, 0.03f, cz, new Vector3(lado, 0.06f, lado), mMadera);
        Caja(g.transform, t, "Pared frontal", 0f, alto * 0.5f, cz - lado * 0.5f, new Vector3(lado + grueso, alto * 0.75f, grueso), mMadera);
        Caja(g.transform, t, "Pared trasera", 0f, alto * 0.5f, cz + lado * 0.5f, new Vector3(lado + grueso, alto, grueso), mMadera);
        Caja(g.transform, t, "Pared izquierda", -lado * 0.5f, alto * 0.5f, cz, new Vector3(grueso, alto, lado), mMadera);
        Caja(g.transform, t, "Pared derecha", lado * 0.5f, alto * 0.5f, cz, new Vector3(grueso, alto, lado), mMadera);

        // Composta que crece con cada residuo.
        GameObject relleno = new GameObject("Relleno composta");
        relleno.transform.SetParent(g.transform, false);
        relleno.transform.SetPositionAndRotation(P(t, 0f, 0.06f, cz), t.rotation);
        relleno.transform.localScale = new Vector3(lado - 0.04f, 0.001f, lado - 0.04f);
        Hijo(PrimitiveType.Cube, "Composta", relleno.transform, new Vector3(0f, 0.5f, 0f), Vector3.zero,
            Vector3.one, mComposta);

        Receptor r = CrearReceptor(g.transform, "Receptor composta", P(t, 0f, 0.55f, cz), t.rotation,
            new Vector3(lado - 0.05f, 1.0f, lado - 0.05f), est, TipoResiduo.Organico);
        r.lineaRechazo = "gen_compost_no";
        S.Etiqueta(g.transform, "<color=#C8A060><b>Composta</b></color>", P(t, 0f, 1.4f, cz), t.rotation);

        float mesa = Mesa(g.transform, t, 0f, 2.0f, 2.4f, 0.8f);
        var items = new (string ruta, string nombre, float tam, TipoResiduo tipo)[]
        {
            ("Garbage/Froots/Orange.prefab", "Naranja", 0.1f, TipoResiduo.Organico),
            ("Garbage/Froots/Orange mold.prefab", "Naranja podrida", 0.1f, TipoResiduo.Organico),
            ("Garbage/Froots/Orange mold.prefab", "Cascara de naranja", 0.08f, TipoResiduo.Organico),
            ("Garbage/Bottles/2/Bottle 2 crumple.prefab", "Botella (no va aqui)", 0.25f, TipoResiduo.PlasticoLata),
        };
        var requeridos = new List<Residuo>();
        for (int i = 0; i < items.Length; i++)
        {
            Vector3 p = P(t, -0.9f + i * 0.6f, 0f, 2.0f);
            p.y = mesa;
            Residuo res = CrearResiduo(g.transform, t, S.RutaHash + items[i].ruta, items[i].nombre, items[i].tam, p, items[i].tipo);
            if (items[i].tipo == TipoResiduo.Organico) requeridos.Add(res);
        }

        ActividadEntrega act = g.AddComponent<ActividadEntrega>();
        act.estacion = est;
        act.receptores = new[] { r };
        act.requeridos = requeridos.ToArray();
        act.etiqueta = "Restos en la composta";
        act.relleno = relleno.transform;
        act.alturaRellenoMax = 0.55f;
    }

    /// <summary>3 · Plantar un árbol: arbolito al hoyo (socket) y regarlo con la regadera.</summary>
    private static void Arbol(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Plantar arbol", t);
        const float hz = 4.4f;
        Caja(g.transform, t, "Monticulo de tierra", 0f, 0.05f, hz, new Vector3(1.8f, 0.05f, 1.8f), mTierra, PrimitiveType.Cylinder);
        GameObject hoyoVisual = Caja(g.transform, t, "Hoyo", 0f, 0.102f, hz, new Vector3(0.5f, 0.004f, 0.5f), mTierraOscura,
            PrimitiveType.Cylinder);
        Object.DestroyImmediate(hoyoVisual.GetComponent<Collider>());

        // Socket del hoyo
        GameObject hoyo = new GameObject("Hoyo (socket)");
        hoyo.transform.SetParent(g.transform, false);
        hoyo.transform.SetPositionAndRotation(P(t, 0f, 0.1f, hz), t.rotation);
        SphereCollider sc = hoyo.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.5f;
        XRSocketInteractor socket = hoyo.AddComponent<XRSocketInteractor>();
        socket.attachTransform = hoyo.transform;
        socket.showInteractableHoverMeshes = true;

        // Arbolito para agarrar (en el suelo, junto al letrero)
        GameObject arbolito = S.Modelo(RutaArbol, "Arbolito", 0.9f * K, true, PrimitiveType.Cylinder, mVerde,
            g.transform, P(t, -1.6f, 0f, 2.6f), t.rotation, out _);
        XRGrabInteractable grabArbol = S.HacerAgarrable(arbolito, 1f, CollisionDetectionMode.Discrete);
        grabArbol.movementType = XRBaseInteractable.MovementType.Kinematic;
        grabArbol.throwOnDetach = false;
        S.Reaparecer(arbolito);

        // Árbol que aparece al plantar y crece al regarlo
        GameObject plantado = S.Modelo(RutaArbol, "Arbol plantado", 3.2f * K, false, PrimitiveType.Cylinder, mVerde,
            g.transform, P(t, 0f, 0.08f, hz), t.rotation, out _);
        foreach (Collider c in plantado.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
        float escalaFinal = plantado.transform.localScale.x;
        plantado.transform.localScale = Vector3.one * escalaFinal * 0.3f;
        plantado.SetActive(false);

        ActividadArbol act = g.AddComponent<ActividadArbol>();
        act.estacion = est;
        act.hoyo = socket;
        act.arbolito = grabArbol;
        act.arbolPlantado = plantado.transform;
        act.escalaFinal = escalaFinal;

        // Regadera sobre una mesita
        float mesa = Mesa(g.transform, t, 1.7f, 2.4f, 0.8f, 0.6f);
        Vector3 pr = P(t, 1.7f, 0f, 2.4f);
        pr.y = mesa + 0.01f * K;
        GameObject regadera = new GameObject("Regadera");
        regadera.transform.SetParent(g.transform, false);
        regadera.transform.SetPositionAndRotation(pr, t.rotation * Quaternion.Euler(0f, -90f, 0f));
        Hijo(PrimitiveType.Cylinder, "Cuerpo", regadera.transform, new Vector3(0f, 0.13f, 0f), Vector3.zero,
            new Vector3(0.24f, 0.13f, 0.24f), mVerde);
        Hijo(PrimitiveType.Cylinder, "Pico", regadera.transform, new Vector3(0.19f, 0.2f, 0f), new Vector3(0f, 0f, -60f),
            new Vector3(0.04f, 0.12f, 0.04f), mVerde);
        Hijo(PrimitiveType.Cube, "Asa", regadera.transform, new Vector3(-0.02f, 0.31f, 0f), Vector3.zero,
            new Vector3(0.22f, 0.03f, 0.04f), mVerde);
        BoxCollider bc = regadera.AddComponent<BoxCollider>();
        bc.center = new Vector3(0.04f, 0.16f, 0f);
        bc.size = new Vector3(0.42f, 0.32f, 0.25f);
        XRGrabInteractable grabRegadera = S.HacerAgarrable(regadera, 0.6f, CollisionDetectionMode.Discrete);
        grabRegadera.movementType = XRBaseInteractable.MovementType.Kinematic;
        grabRegadera.throwOnDetach = false;
        S.Reaparecer(regadera);

        GameObject boquilla = new GameObject("Boquilla");
        boquilla.transform.SetParent(regadera.transform, false);
        boquilla.transform.localPosition = new Vector3(0.29f, 0.27f, 0f);
        boquilla.transform.localRotation = Quaternion.LookRotation(new Vector3(1f, 0.27f, 0f));
        ParticleSystem agua = CrearChorro(boquilla.transform, "Agua", 60f, 1.2f, 0.035f, false);

        Regadera reg = regadera.AddComponent<Regadera>();
        reg.boquilla = boquilla.transform;
        reg.agua = agua;
        reg.objetivo = act;
        reg.radioAcierto = 1.5f * K;
    }

    /// <summary>4 · Ahorro de energía: tres interruptores apagan tres faroles encendidos de día.</summary>
    private static void Energia(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Apagar luces", t);
        ActividadInterruptores act = g.AddComponent<ActividadInterruptores>();
        act.estacion = est;
        act.focoApagado = mFocoOff;

        var luces = new List<Light>();
        var focos = new List<Renderer>();
        float[] xs = { -2f, 0f, 2f };
        for (int i = 0; i < xs.Length; i++)
        {
            Caja(g.transform, t, $"Farol {i + 1}", xs[i], 1.25f, 5.4f, new Vector3(0.08f, 1.25f, 0.08f), mMetal,
                PrimitiveType.Cylinder);
            GameObject foco = Caja(g.transform, t, $"Foco {i + 1}", xs[i], 2.6f, 5.4f, Vector3.one * 0.35f, mFocoOn,
                PrimitiveType.Sphere);
            Object.DestroyImmediate(foco.GetComponent<Collider>());
            focos.Add(foco.GetComponent<Renderer>());

            GameObject luzGO = new GameObject($"Luz {i + 1}");
            luzGO.transform.SetParent(foco.transform.parent, false);
            luzGO.transform.position = foco.transform.position;
            Light luz = luzGO.AddComponent<Light>();
            luz.type = LightType.Point;
            luz.range = 4f * K;
            luz.intensity = 4f;
            luz.color = new Color(1f, 0.85f, 0.55f);
            luces.Add(luz);
        }
        act.luces = luces.ToArray();
        act.focos = focos.ToArray();

        // Tablero con interruptores
        Caja(g.transform, t, "Tablero", 0f, 0.5f, 2.6f, new Vector3(1.4f, 1.0f, 0.3f), mPedestal);
        for (int i = 0; i < xs.Length; i++)
        {
            float bx = -0.45f + 0.45f * i;
            GameObject boton = Boton(g.transform, t, $"Interruptor {i + 1}", bx, 1.03f, 2.6f, mBotonAmarillo);
            UnityEventTools.AddIntPersistentListener(boton.GetComponent<XRSimpleInteractable>().selectEntered, act.Apagar, i);
            TextoChico(g.transform, (i + 1).ToString(), P(t, bx, 1.07f, 2.42f), t.rotation);
        }
        S.Etiqueta(g.transform, "<b>Interruptores</b>", P(t, 0f, 1.45f, 2.6f), t.rotation);
    }

    /// <summary>5 · Cuidado del agua: cerrar la llave que gotea y poner el tambo bajo el canalón.</summary>
    private static void Agua(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Cuidar el agua", t);
        ActividadAgua act = g.AddComponent<ActividadAgua>();
        act.estacion = est;

        // Llave que gotea
        const float lx = -1.7f, lz = 4.0f;
        Caja(g.transform, t, "Tubo", lx, 0.5f, lz, new Vector3(0.08f, 0.5f, 0.08f), mMetal, PrimitiveType.Cylinder);
        GameObject pico = Caja(g.transform, t, "Pico de la llave", lx, 0.95f, lz - 0.15f, new Vector3(0.06f, 0.15f, 0.06f),
            mMetal, PrimitiveType.Cylinder);
        pico.transform.rotation = t.rotation * Quaternion.Euler(90f, 0f, 0f);
        GameObject perilla = Boton(g.transform, t, "Perilla (cerrar llave)", lx, 1.05f, lz, mBotonRojo);
        UnityEventTools.AddVoidPersistentListener(perilla.GetComponent<XRSimpleInteractable>().selectEntered, act.CerrarLlave);
        GameObject charco = Caja(g.transform, t, "Charco", lx, 0.005f, lz - 0.3f, new Vector3(0.5f, 0.003f, 0.5f), mAguaNivel,
            PrimitiveType.Cylinder);
        Object.DestroyImmediate(charco.GetComponent<Collider>());
        GameObject gota = new GameObject("Goteo");
        gota.transform.SetParent(g.transform, false);
        gota.transform.SetPositionAndRotation(P(t, lx, 0.92f, lz - 0.3f), Quaternion.LookRotation(Vector3.down));
        act.goteo = CrearChorro(gota.transform, "Gotas", 6f, 0.1f, 0.045f, true);
        act.perilla = perilla.transform;
        S.Etiqueta(g.transform, "<b>Llave</b>", P(t, lx, 1.55f, lz), t.rotation);

        // Muro con techo y canalón
        const float cx = 1.6f, cz = 4.8f;
        Caja(g.transform, t, "Muro", 1.4f, 1.2f, 5.5f, new Vector3(2.2f, 2.4f, 0.2f), mTablero);
        Caja(g.transform, t, "Techo", 1.4f, 2.45f, 5.1f, new Vector3(2.4f, 0.08f, 1.0f), mMadera);
        Caja(g.transform, t, "Canalon", cx, 1.65f, cz, new Vector3(0.07f, 0.75f, 0.07f), mMetal, PrimitiveType.Cylinder);
        GameObject chorro = new GameObject("Chorro del canalon");
        chorro.transform.SetParent(g.transform, false);
        chorro.transform.SetPositionAndRotation(P(t, cx, 0.88f, cz), Quaternion.LookRotation(Vector3.down));
        act.chorroCanalon = CrearChorro(chorro.transform, "Lluvia", 70f, 0.6f, 0.05f, false);

        GameObject marca = Caja(g.transform, t, "Lugar del tambo", cx, 0.01f, cz, new Vector3(0.75f, 0.005f, 0.75f),
            mPlataforma, PrimitiveType.Cylinder);
        Object.DestroyImmediate(marca.GetComponent<Collider>());

        GameObject lugar = new GameObject("Lugar del tambo (socket)");
        lugar.transform.SetParent(g.transform, false);
        lugar.transform.SetPositionAndRotation(P(t, cx, 0.4f, cz), t.rotation);
        SphereCollider sc = lugar.AddComponent<SphereCollider>();
        sc.isTrigger = true;
        sc.radius = 0.5f;
        GameObject anclaje = new GameObject("Anclaje");
        anclaje.transform.SetParent(lugar.transform, false);
        anclaje.transform.SetPositionAndRotation(P(t, cx, 0.015f, cz), t.rotation);
        XRSocketInteractor socket = lugar.AddComponent<XRSocketInteractor>();
        socket.attachTransform = anclaje.transform;
        socket.showInteractableHoverMeshes = true;
        act.lugarTambo = socket;

        // Tambo azul
        GameObject tambo = new GameObject("Tambo azul");
        tambo.transform.SetParent(g.transform, false);
        tambo.transform.SetPositionAndRotation(P(t, 0.2f, 0.01f, 2.3f), t.rotation);
        Hijo(PrimitiveType.Cylinder, "Cuerpo", tambo.transform, new Vector3(0f, 0.4f, 0f), Vector3.zero,
            new Vector3(0.5f, 0.4f, 0.5f), mTambo);
        GameObject nivel = new GameObject("Nivel de agua");
        nivel.transform.SetParent(tambo.transform, false);
        nivel.transform.localPosition = new Vector3(0f, 0.02f, 0f);
        Hijo(PrimitiveType.Cylinder, "Agua", nivel.transform, new Vector3(0f, 0.38f, 0f), Vector3.zero,
            new Vector3(0.52f, 0.38f, 0.52f), mAguaNivel);
        BoxCollider bc = tambo.AddComponent<BoxCollider>();
        bc.center = new Vector3(0f, 0.4f, 0f);
        bc.size = new Vector3(0.5f, 0.8f, 0.5f);
        XRGrabInteractable grab = S.HacerAgarrable(tambo, 2f, CollisionDetectionMode.Discrete);
        grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
        grab.throwOnDetach = false;
        S.Reaparecer(tambo);
        act.tambo = grab;
        act.aguaTambo = nivel.transform;
    }

    /// <summary>6 · Limpieza del parque: recoger basura (y los desechos del perrito) contra reloj.</summary>
    private static void Parque(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Limpiar el parque", t);

        Vector3 pb = P(t, 0f, 0f, 5.6f);
        GameObject bote = S.Modelo(S.RutaBote, "Bote del parque", 1.0f * K, false, PrimitiveType.Cylinder, mPedestal,
            g.transform, pb, t.rotation, out _);
        float tope = S.Limites(bote).max.y;
        Receptor r = CrearReceptor(g.transform, "Receptor bote", new Vector3(pb.x, tope + 0.3f * K, pb.z), t.rotation,
            new Vector3(0.9f, 0.8f, 0.9f), est, TipoResiduo.Basura);
        S.Etiqueta(g.transform, "<b>Basura</b>", new Vector3(pb.x, tope + 0.8f * K, pb.z), t.rotation);

        GameObject perro = S.Modelo(RutaPerro, "Perrito", 0.75f * K, false, PrimitiveType.Capsule, mTierra,
            g.transform, P(t, -2.6f, 0f, 4.6f), t.rotation * Quaternion.Euler(0f, 140f, 0f), out _);
        perro.isStatic = false;

        var items = new (string ruta, string nombre, float tam, float x, float z)[]
        {
            ("Garbage/Canned/Soda/Soda can 1 red.prefab", "Lata tirada", 0.13f, 2.9f, 1.6f),
            ("Garbage/Bottles/2/Bottle 2 crumple dirt.prefab", "Botella tirada", 0.25f, -2.9f, 2.2f),
            ("Garbage/Pizza box/Pizza box crumple 2.prefab", "Caja tirada", 0.32f, 3.2f, 5.8f),
            ("Recycle cardboard/Crumpled cardboard Closed Type 2.prefab", "Carton tirado", 0.3f, -1.4f, 7.6f),
            ("Garbage/Gallon/Gallon 2 plastic.prefab", "Galon tirado", 0.3f, 1.6f, 7.9f),
        };
        var requeridos = new List<Residuo>();
        foreach (var it in items)
            requeridos.Add(CrearResiduo(g.transform, t, S.RutaHash + it.ruta, it.nombre, it.tam, P(t, it.x, 0f, it.z),
                TipoResiduo.Basura));

        // Desechos del perrito
        foreach (Vector2 c in new[] { new Vector2(-1.9f, 3.6f), new Vector2(-3.1f, 6.2f) })
        {
            GameObject caca = Caja(g.transform, t, "Desecho del perrito", c.x, 0.04f, c.y, new Vector3(0.14f, 0.07f, 0.14f),
                mCaca, PrimitiveType.Sphere);
            XRGrabInteractable grab = S.HacerAgarrable(caca, 0.1f, CollisionDetectionMode.Discrete);
            grab.throwOnDetach = true;
            S.Reaparecer(caca);
            Residuo res = caca.AddComponent<Residuo>();
            res.tipo = TipoResiduo.Basura;
            requeridos.Add(res);
        }

        ActividadEntrega act = g.AddComponent<ActividadEntrega>();
        act.estacion = est;
        act.receptores = new[] { r };
        act.requeridos = requeridos.ToArray();
        act.etiqueta = "Basura recogida";
        act.tiempoLimite = 120f;
        act.puntosExtra = 50;
    }

    /// <summary>7 · Entrega al camión: subir las tres bolsas; el camión toca la bocina y se va.</summary>
    private static void Camion(Transform t, Estacion est)
    {
        GameObject g = S.Grupo("Actividad - Entregar al camion", t);

        GameObject camion = CrearCamion(g.transform, t);
        Bounds b = S.Limites(camion);
        Vector3 local = new Vector3(
            Mathf.Abs(Vector3.Dot(b.size, t.right)), b.size.y, Mathf.Abs(Vector3.Dot(b.size, t.forward)));
        Receptor r = CrearReceptor(g.transform, "Receptor camion", new Vector3(b.center.x, b.center.y, b.center.z), t.rotation,
            new Vector3(local.x / K + 1f, local.y / K + 1f, local.z / K + 1f), est, TipoResiduo.Bolsa);
        r.lineaRechazo = "";

        CamionSeVa seVa = camion.AddComponent<CamionSeVa>();
        seVa.direccion = t.right;
        seVa.distancia = 45f * K;
        AudioSource bocina = camion.AddComponent<AudioSource>();
        bocina.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(S.RutaAlarma);
        bocina.playOnAwake = false;
        bocina.spatialBlend = 1f;
        bocina.minDistance = 3f * K;
        bocina.maxDistance = 60f * K;
        seVa.bocina = bocina;

        var requeridos = new List<Residuo>();
        float[] xs = { -1.3f, 0f, 1.3f };
        for (int i = 0; i < xs.Length; i++)
        {
            Residuo res = CrearResiduo(g.transform, t, S.RutaBolsa, $"Bolsa separada {i + 1}", 0.55f, P(t, xs[i], 0f, 2.3f),
                TipoResiduo.Bolsa);
            res.Grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            requeridos.Add(res);
        }

        ActividadEntrega act = g.AddComponent<ActividadEntrega>();
        act.estacion = est;
        act.receptores = new[] { r };
        act.requeridos = requeridos.ToArray();
        act.etiqueta = "Bolsas entregadas";
        UnityEventTools.AddVoidPersistentListener(act.alTerminar, seVa.Irse);
    }

    /// <summary>8 · Parada del eco-bus: subir a la plataforma regresa al jugador a la bienvenida y termina el recorrido.</summary>
    private static void EcoBus(Transform t, Estacion est, Transform raiz, Transform zona)
    {
        GameObject g = S.Grupo("Actividad - Eco-bus", t);
        Caja(g.transform, t, "Techo", 0f, 2.4f, 5.3f, new Vector3(3.2f, 0.1f, 1.5f), mVerde);
        Caja(g.transform, t, "Pared", 0f, 1.2f, 5.95f, new Vector3(3.2f, 2.4f, 0.06f), mVidrio);
        Caja(g.transform, t, "Poste izq", -1.55f, 1.2f, 4.6f, new Vector3(0.08f, 2.4f, 0.08f), mMetal);
        Caja(g.transform, t, "Poste der", 1.55f, 1.2f, 4.6f, new Vector3(0.08f, 2.4f, 0.08f), mMetal);
        Caja(g.transform, t, "Banca", 0f, 0.45f, 5.6f, new Vector3(2.4f, 0.08f, 0.45f), mMadera);
        S.Etiqueta(g.transform, "<color=#7CFF7C><b>ECO-BUS</b></color>\n<size=60%>Súbete a la plataforma</size>",
            P(t, 0f, 2.95f, 5.3f), t.rotation);

        // Plataforma
        Vector3 pp = P(t, 0f, 0f, 3.2f);
        GameObject plataforma = new GameObject("Plataforma eco-bus");
        plataforma.transform.SetParent(g.transform, false);
        plataforma.transform.SetPositionAndRotation(pp, t.rotation);
        BoxCollider trigger = plataforma.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1f, 0f);
        trigger.size = new Vector3(1.6f, 2f, 1.6f);
        S.PlataformaVisual(plataforma.transform, pp, t.rotation, mPlataforma);

        // Destino: frente a la mesa de bienvenida, como al inicio.
        GameObject regreso = new GameObject("Regreso eco-bus");
        regreso.transform.SetParent(raiz, false);
        regreso.transform.SetPositionAndRotation(S.EnSuelo(zona, new Vector3(0f, 0f, -2.3f)), zona.rotation);

        VRPlatformTeleporter tp = plataforma.AddComponent<VRPlatformTeleporter>();
        tp.destinationPoint = regreso.transform;
        tp.requiereEstacion = est;
        UnityEventTools.AddVoidPersistentListener(tp.alTeletransportar, est.Completar);
    }

    // ------------------------------------------------------------------
    // Piezas
    // ------------------------------------------------------------------

    private static void ConectarTeleportInicial(Transform zona, Estacion est1)
    {
        VRPlatformTeleporter tp = zona.GetComponentInChildren<VRPlatformTeleporter>(true);
        GameObject destino = S.BuscarPorNombre("Teleport Destino");
        if (tp == null || tp.destinationPoint == null || destino == null)
        {
            Debug.LogWarning("[Vecindario VR] No encontré la plataforma de teletransporte de la zona; la estación 1 se alcanza caminando.");
            return;
        }

        // El destino queda justo antes de la estación 1, mirando hacia su actividad.
        Transform t1 = est1.transform;
        Undo.RecordObject(destino.transform, "Mover destino");
        destino.transform.SetPositionAndRotation(P(t1, 0f, 0f, -2.5f), t1.rotation); // el punto de llegada es hijo del destino

        Undo.RecordObject(tp, "Conectar teletransporte");
        tp.requiereEstacion = est1;
        est1.caminoDesdeAnterior = new[] { tp.transform, tp.destinationPoint };
        EditorUtility.SetDirty(tp);
    }

    private static GameObject CrearCamion(Transform padre, Transform t)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RutaCamion);
        GameObject camion;
        if (prefab != null)
        {
            camion = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(camion, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        }
        else
        {
            camion = GameObject.CreatePrimitive(PrimitiveType.Cube);
            camion.GetComponent<Renderer>().sharedMaterial = mVerde;
        }
        camion.name = "Camion de basura";
        camion.transform.SetParent(padre, false);
        camion.transform.SetPositionAndRotation(Vector3.zero, t.rotation);

        foreach (MonoBehaviour mb in camion.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
        foreach (Rigidbody rb in camion.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
        foreach (Collider c in camion.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);

        // Mismo tamaño que el camión del vecindario (si está en la escena); si no, ~8 m humanos de largo.
        GameObject referencia = S.BuscarPorNombre("Garbage_truck_damage");
        if (referencia != null && prefab != null)
        {
            Vector3 ls = referencia.transform.lossyScale;
            camion.transform.localScale = new Vector3(ls.x / K, ls.y / K, ls.z / K);
        }
        else
        {
            Bounds b0 = S.Limites(camion);
            float mayor = Mathf.Max(b0.size.x, b0.size.y, b0.size.z);
            if (mayor > 0.001f) camion.transform.localScale *= 8f * K / mayor;
        }

        // Que su lado largo quede a lo largo del eje X de la estación.
        Bounds b = S.Limites(camion);
        if (Mathf.Abs(Vector3.Dot(b.size, t.forward)) > Mathf.Abs(Vector3.Dot(b.size, t.right)))
            camion.transform.rotation = t.rotation * Quaternion.Euler(0f, 90f, 0f);

        // Probar varias posiciones dentro de la estación hasta que el camión no choque con nada.
        var propios = new HashSet<Collider>(t.GetComponentsInChildren<Collider>(true));
        var opciones = new[]
        {
            new Vector2(0f, 6.2f), new Vector2(0f, 7.5f), new Vector2(1.5f, 6.5f), new Vector2(-1.5f, 6.5f),
            new Vector2(0f, 9f), new Vector2(3f, 7f), new Vector2(-3f, 7f), new Vector2(0f, -4f)
        };
        bool libre = false;
        foreach (Vector2 o in opciones)
        {
            b = S.Limites(camion);
            Vector3 destino = P(t, o.x, 0f, o.y);
            camion.transform.position += new Vector3(destino.x - b.center.x, destino.y - b.min.y, destino.z - b.center.z);
            b = S.Limites(camion);
            Vector3 mitad = new Vector3(b.extents.x + 0.3f * K, Mathf.Min(b.extents.y, 1.5f * K), b.extents.z + 0.3f * K);
            if (S.Despejado(new Vector3(b.center.x, b.min.y, b.center.z), mitad, Quaternion.identity, propios))
            {
                libre = true;
                break;
            }
        }
        if (!libre)
        {
            b = S.Limites(camion);
            Vector3 destino = P(t, 0f, 0f, 6.2f);
            camion.transform.position += new Vector3(destino.x - b.center.x, destino.y - b.min.y, destino.z - b.center.z);
            Debug.LogWarning("[Vecindario VR] El camión de la estación 7 no encontró un lugar totalmente libre; revisa que no choque.");
        }

        b = S.Limites(camion);
        BoxCollider box = camion.AddComponent<BoxCollider>();
        Vector3 s = camion.transform.lossyScale;
        box.center = camion.transform.InverseTransformPoint(b.center);
        Vector3 tamLocal = Quaternion.Inverse(camion.transform.rotation) * b.size;
        box.size = new Vector3(Mathf.Abs(tamLocal.x) / s.x, Mathf.Abs(tamLocal.y) / s.y, Mathf.Abs(tamLocal.z) / s.z);
        return camion;
    }

    private static Residuo CrearResiduo(Transform padre, Transform t, string ruta, string nombre, float tamano, Vector3 pos,
        TipoResiduo tipo)
    {
        GameObject go = S.Modelo(ruta, nombre, tamano * K, true, PrimitiveType.Cube, mRespaldo, padre, pos,
            t.rotation * Quaternion.Euler(0f, Random.Range(-30f, 30f), 0f), out _);
        XRGrabInteractable grab = S.HacerAgarrable(go, 0.3f, CollisionDetectionMode.ContinuousDynamic);
        grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        grab.throwOnDetach = true;
        S.Reaparecer(go);
        Residuo r = go.AddComponent<Residuo>();
        r.tipo = tipo;
        return r;
    }

    private static Receptor CrearReceptor(Transform padre, string nombre, Vector3 centro, Quaternion rot, Vector3 tamano,
        Estacion est, params TipoResiduo[] tipos)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(centro, rot);
        BoxCollider bc = go.AddComponent<BoxCollider>();
        bc.isTrigger = true;
        bc.size = tamano;
        Receptor r = go.AddComponent<Receptor>();
        r.aceptados = tipos;
        r.estacion = est;
        return r;
    }

    /// <summary>Mesa (m humanos). Devuelve la altura (mundo) de la cubierta.</summary>
    private static float Mesa(Transform padre, Transform t, float x, float z, float ancho, float fondo)
    {
        const float alto = 0.8f;
        GameObject m = Caja(padre, t, "Mesa", x, alto * 0.5f, z, new Vector3(ancho, alto, fondo), mMesa);
        return m.transform.position.y + alto * 0.5f * K;
    }

    private static GameObject Boton(Transform padre, Transform t, string nombre, float x, float y, float z, Material mat)
    {
        GameObject b = Caja(padre, t, nombre, x, y, z, new Vector3(0.16f, 0.03f, 0.16f), mat, PrimitiveType.Cylinder);
        Object.DestroyImmediate(b.GetComponent<Collider>());
        b.AddComponent<BoxCollider>();
        b.AddComponent<XRSimpleInteractable>();
        XRPokeFilter poke = b.AddComponent<XRPokeFilter>();
        poke.pokeConfiguration = new PokeThresholdDatumProperty(new PokeThresholdData { pokeDirection = PokeAxis.NegativeY });
        return b;
    }

    /// <summary>Primitiva colocada en coordenadas locales de la estación (m humanos; y = altura del centro sobre el suelo).</summary>
    private static GameObject Caja(Transform padre, Transform t, string nombre, float x, float y, float z, Vector3 tam,
        Material mat, PrimitiveType tipo = PrimitiveType.Cube)
    {
        return S.Primitiva(tipo, nombre, padre, P(t, x, y, z), t.rotation, tam, mat);
    }

    /// <summary>Primitiva hija con transform local; sin collider.</summary>
    private static GameObject Hijo(PrimitiveType tipo, string nombre, Transform padre, Vector3 pos, Vector3 euler, Vector3 escala,
        Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(tipo);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = escala;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    /// <summary>Punto en el suelo bajo la coordenada local (x, z) de la estación, elevado y metros humanos.</summary>
    private static Vector3 P(Transform t, float x, float y, float z)
    {
        Vector3 w = t.TransformPoint(new Vector3(x, 0f, z));
        w.y = S.Suelo(w) + y * t.lossyScale.y;
        return w;
    }

    private static void TextoChico(Transform padre, string texto, Vector3 pos, Quaternion rot)
    {
        GameObject go = new GameObject("Numero");
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(pos, rot * Quaternion.Euler(50f, 0f, 0f));
        TextMeshPro tmp = go.AddComponent<TextMeshPro>();
        tmp.text = texto;
        tmp.fontSize = 1.2f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.rectTransform.sizeDelta = new Vector2(0.3f, 0.2f);
    }

    /// <summary>Sistema de partículas de agua; el chorro sale hacia el eje Z del padre.</summary>
    private static ParticleSystem CrearChorro(Transform padre, string nombre, float porSegundo, float velocidad, float tamano,
        bool alIniciar)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = alIniciar;
        main.loop = true;
        main.startLifetime = 1.0f;
        main.startSpeed = velocidad * K;
        main.startSize = tamano * K;
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.maxParticles = 400;
        main.startColor = new Color(0.55f, 0.8f, 1f, 0.9f);

        var emission = ps.emission;
        emission.rateOverTime = porSegundo;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 6f;
        shape.radius = 0.01f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = mParticulaAgua;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return ps;
    }

    private static void CrearMateriales()
    {
        mPoste = S.Mat("VR_PosteLetrero", new Color(0.36f, 0.23f, 0.12f));
        mTablero = S.Mat("VR_TableroLetrero", new Color(0.1f, 0.38f, 0.18f));
        mMesa = S.Mat("VR_Mesa", new Color(0.55f, 0.36f, 0.2f));
        mPedestal = S.Mat("VR_Pedestal", new Color(0.18f, 0.18f, 0.2f));
        mMadera = S.Mat("VR_Madera", new Color(0.5f, 0.33f, 0.17f));
        mTierra = S.Mat("VR_Tierra", new Color(0.36f, 0.25f, 0.15f), 0.1f);
        mTierraOscura = S.Mat("VR_TierraOscura", new Color(0.16f, 0.1f, 0.05f), 0.05f);
        mComposta = S.Mat("VR_Composta", new Color(0.22f, 0.15f, 0.07f), 0.05f);
        mMetal = S.Mat("VR_Metal", new Color(0.55f, 0.57f, 0.6f), 0.7f);
        mBotonRojo = S.Mat("VR_BotonRojo", new Color(0.85f, 0.05f, 0.05f), 0.7f, true);
        mBotonAmarillo = S.Mat("VR_BotonAmarillo", new Color(1f, 0.75f, 0.05f), 0.7f, true);
        mFocoOn = S.Mat("VR_FocoEncendido", new Color(1f, 0.9f, 0.55f), 0.8f, true);
        mFocoOff = S.Mat("VR_FocoApagado", new Color(0.35f, 0.35f, 0.33f), 0.6f);
        mTambo = S.Mat("VR_Tambo", new Color(0.1f, 0.35f, 0.85f), 0.5f);
        mAguaNivel = S.Mat("VR_Agua", new Color(0.35f, 0.75f, 1f), 0.9f, true);
        mPlataforma = S.Mat("VR_TeleportEntrada", new Color(0.1f, 0.85f, 0.35f), 0.5f, true);
        mVerde = S.Mat("VR_VerdeEco", new Color(0.15f, 0.6f, 0.25f), 0.5f);
        mCaca = S.Mat("VR_Desecho", new Color(0.3f, 0.18f, 0.08f), 0.4f);
        mVidrio = S.Mat("VR_Vidrio", new Color(0.55f, 0.75f, 0.85f), 0.9f);
        mRespaldo = S.Mat("VR_Respaldo", new Color(0.7f, 0.7f, 0.7f));
        mParticulaAgua = MatParticula("VR_ParticulaAgua", new Color(0.6f, 0.85f, 1f, 0.85f));
    }

    private static Material MatParticula(string nombre, Color color)
    {
        string ruta = $"{S.CarpetaMat}/{nombre}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null)
        {
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Particles/Standard Unlit");
            m = new Material(sh);
            AssetDatabase.CreateAsset(m, ruta);
        }
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Color")) m.SetColor("_Color", color);
        EditorUtility.SetDirty(m);
        return m;
    }

    // ------------------------------------------------------------------
    // Ubicación
    // ------------------------------------------------------------------

    /// <summary>Centros posibles de estación sobre una cuadrícula del terreno.</summary>
    private static List<Vector3> Candidatos(float alturaPueblo, HashSet<Collider> ignorar)
    {
        var lista = new List<Vector3>();
        Vector3 mitad = MitadEstacion * K;
        float paso = 2f * K;
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 tp = t.transform.position;
            Vector3 tam = t.terrainData.size;
            for (float x = tp.x + mitad.x; x <= tp.x + tam.x - mitad.x; x += paso)
            {
                for (float z = tp.z + mitad.z; z <= tp.z + tam.z - mitad.z; z += paso)
                {
                    Vector3 c = new Vector3(x, 0f, z);
                    c.y = S.AlturaTerreno(c);
                    if (!S.TerrenoParejo(c, mitad, Quaternion.identity, alturaPueblo, 0.6f * K)) continue;
                    c.y = S.Suelo(c);
                    if (!SinArboles(c, mitad, Quaternion.identity)) continue;
                    if (!S.Despejado(c, mitad, Quaternion.identity, ignorar)) continue;
                    lista.Add(c);
                }
            }
        }
        return lista;
    }

    /// <summary>
    /// Escoge el siguiente centro: a ~19 m humanos del anterior, lejos de las demás estaciones,
    /// con camino recto despejado desde la anterior y sin alejarse demasiado de la bienvenida.
    /// </summary>
    private static bool ElegirLugar(List<Vector3> candidatos, Vector3 anterior, Vector3 inicio, List<Vector3> ocupadas,
        HashSet<Collider> ignorar, out Vector3 elegido)
    {
        elegido = Vector3.zero;
        foreach (bool exigirCamino in new[] { true, false })
        {
            float mejor = float.PositiveInfinity;
            bool hay = false;
            foreach (Vector3 c in candidatos)
            {
                float d = UtilRecorrido.DistanciaPlana(anterior, c);
                if (d < 13f * K || d > (exigirCamino ? 32f : 60f) * K) continue;

                bool lejos = true;
                foreach (Vector3 o in ocupadas)
                    if (UtilRecorrido.DistanciaPlana(o, c) < 12f * K) { lejos = false; break; }
                if (!lejos) continue;

                float puntaje = Mathf.Abs(d - DistanciaIdeal * K) + 0.3f * UtilRecorrido.DistanciaPlana(inicio, c);
                if (puntaje >= mejor) continue;
                if (exigirCamino && !CaminoLibre(anterior, c, ignorar)) continue;

                mejor = puntaje;
                elegido = c;
                hay = true;
            }
            if (hay) return true;
        }
        return false;
    }

    /// <summary>
    /// Para cada estación calcula un camino que rodea casas, montañas y árboles desde la estación anterior
    /// y lo guarda como puntos intermedios (objetos "Camino N" dentro de "Caminos"). Devuelve los tramos sin camino.
    /// </summary>
    private static int TrazarCaminos(Transform raiz, Transform zona, List<Estacion> estaciones, float alturaPueblo)
    {
        Physics.SyncTransforms();
        var propios = new HashSet<Collider>(raiz.GetComponentsInChildren<Collider>(true));
        propios.UnionWith(zona.GetComponentsInChildren<Collider>(true));
        var buscador = new CaminosRecorrido(1.5f * K, 0.5f * K, 2f * K, alturaPueblo, 0.8f * K, propios,
            (c, m) => !SinArboles(c, m, Quaternion.identity));

        GameObject contenedor = S.Grupo("Caminos", raiz);
        int fallas = 0;
        for (int i = 1; i < estaciones.Count; i++)
        {
            Estacion e = estaciones[i];
            EditorUtility.DisplayProgressBar("Vecindario VR", $"Trazando caminos ({i} de {estaciones.Count - 1})...",
                i / (float)estaciones.Count);

            // La estación 1 empieza en el destino del teletransporte (ya está en su camino).
            var previos = new List<Transform>();
            Vector3 desde = estaciones[i - 1].transform.position;
            if (e.caminoDesdeAnterior != null && e.caminoDesdeAnterior.Length > 0)
            {
                previos.AddRange(e.caminoDesdeAnterior);
                desde = previos[previos.Count - 1].position;
            }

            List<Vector3> puntos = buscador.Buscar(desde, e.transform.position);
            if (puntos == null)
            {
                fallas++;
                Debug.LogWarning($"[Vecindario VR] Sin camino libre hacia la estación {e.numero}; las flechas irán en línea recta.");
                continue;
            }

            GameObject tramo = S.Grupo($"Camino {e.numero}", contenedor.transform);
            for (int k = 0; k < puntos.Count; k++)
            {
                GameObject punto = S.Grupo($"Punto {k + 1}", tramo.transform);
                punto.transform.position = puntos[k];
                previos.Add(punto.transform);
            }
            e.caminoDesdeAnterior = previos.ToArray();
            Debug.Log($"[Vecindario VR] Camino hacia la estación {e.numero}: {puntos.Count} vueltas.");
        }
        EditorUtility.ClearProgressBar();
        return fallas;
    }

    /// <summary>Límites de las casas (House1..N), ordenadas por recorrido del vecino más cercano.</summary>
    private static List<Bounds> CasasEnOrden(Vector3 desde)
    {
        var pendientes = new List<Bounds>();
        foreach (Transform t in S.TodosLosObjetos())
            if (t.gameObject.activeInHierarchy && S.EsCasa(t)) pendientes.Add(S.Limites(t.gameObject));

        var orden = new List<Bounds>();
        Vector3 actual = desde;
        while (pendientes.Count > 0)
        {
            int mejor = 0;
            for (int i = 1; i < pendientes.Count; i++)
                if (UtilRecorrido.DistanciaPlana(actual, pendientes[i].center) <
                    UtilRecorrido.DistanciaPlana(actual, pendientes[mejor].center)) mejor = i;
            orden.Add(pendientes[mejor]);
            actual = pendientes[mejor].center;
            pendientes.RemoveAt(mejor);
        }
        return orden;
    }

    /// <summary>Distancia horizontal de un punto al rectángulo de una casa (0 si está dentro).</summary>
    private static float DistanciaACasa(Bounds b, Vector3 p)
    {
        float dx = Mathf.Max(b.min.x - p.x, 0f, p.x - b.max.x);
        float dz = Mathf.Max(b.min.z - p.z, 0f, p.z - b.max.z);
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    /// <summary>Un lugar libre al lado de la casa (a 1-14 m humanos de ella), lo más cerca posible de la estación anterior.</summary>
    private static bool ElegirJuntoACasa(List<Vector3> candidatos, Bounds casa, Vector3 anterior, List<Vector3> ocupadas,
        HashSet<Collider> ignorar, out Vector3 elegido, System.Func<Vector3, bool> extra = null)
    {
        elegido = Vector3.zero;
        foreach (float maximo in new[] { 14f, 25f })
        {
            float mejor = float.PositiveInfinity;
            bool hay = false;
            foreach (Vector3 c in candidatos)
            {
                float dc = DistanciaACasa(casa, c);
                if (dc < 1f * K || dc > maximo * K) continue;

                bool lejos = true;
                foreach (Vector3 o in ocupadas)
                    if (UtilRecorrido.DistanciaPlana(o, c) < 12f * K) { lejos = false; break; }
                if (!lejos) continue;

                float puntaje = UtilRecorrido.DistanciaPlana(anterior, c) + 2f * dc;
                if (puntaje >= mejor) continue;
                if (extra != null && !extra(c)) continue;
                mejor = puntaje;
                elegido = c;
                hay = true;
            }
            if (hay) return true;
        }
        return false;
    }

    private static bool CaminoLibre(Vector3 a, Vector3 b, HashSet<Collider> ignorar)
    {
        Vector3 arriba = Vector3.up * 1.7f * K;
        foreach (RaycastHit h in Physics.RaycastAll(a + arriba, (b - a).normalized, Vector3.Distance(a, b), ~0,
                     QueryTriggerInteraction.Ignore))
        {
            if (h.collider is TerrainCollider || ignorar.Contains(h.collider)) continue;
            if (h.collider.GetComponentInParent<Estacion>() != null) continue; // las piezas de la estación anterior
            return false;
        }
        // Que el terreno no suba entre ambas (sin cerros en medio).
        float baseY = Mathf.Max(a.y, b.y);
        for (int i = 1; i < 10; i++)
        {
            float h = S.AlturaTerreno(Vector3.Lerp(a, b, i / 10f));
            if (!float.IsNaN(h) && h > baseY + 1f * K) return false;
        }
        return true;
    }

    private static Dictionary<Vector2Int, List<Vector3>> ArbolesDelTerreno()
    {
        var celdas = new Dictionary<Vector2Int, List<Vector3>>();
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 tp = t.transform.position;
            Vector3 tam = t.terrainData.size;
            foreach (TreeInstance ti in t.terrainData.treeInstances)
            {
                Vector3 a = tp + Vector3.Scale(ti.position, tam);
                var celda = new Vector2Int(Mathf.FloorToInt(a.x / CeldaArboles), Mathf.FloorToInt(a.z / CeldaArboles));
                if (!celdas.TryGetValue(celda, out List<Vector3> l)) celdas[celda] = l = new List<Vector3>();
                l.Add(a);
            }
        }
        return celdas;
    }

    private static bool SinArboles(Vector3 centro, Vector3 mitad, Quaternion rot)
    {
        float radio = Mathf.Sqrt(mitad.x * mitad.x + mitad.z * mitad.z);
        int x0 = Mathf.FloorToInt((centro.x - radio) / CeldaArboles), x1 = Mathf.FloorToInt((centro.x + radio) / CeldaArboles);
        int z0 = Mathf.FloorToInt((centro.z - radio) / CeldaArboles), z1 = Mathf.FloorToInt((centro.z + radio) / CeldaArboles);
        Quaternion inv = Quaternion.Inverse(rot);
        for (int cx = x0; cx <= x1; cx++)
        {
            for (int cz = z0; cz <= z1; cz++)
            {
                if (!arboles.TryGetValue(new Vector2Int(cx, cz), out List<Vector3> l)) continue;
                foreach (Vector3 a in l)
                {
                    Vector3 loc = inv * (a - centro);
                    if (Mathf.Abs(loc.x) < mitad.x && Mathf.Abs(loc.z) < mitad.z) return false;
                }
            }
        }
        return true;
    }

    // ------------------------------------------------------------------
    // Voces
    // ------------------------------------------------------------------

    [MenuItem(S.Menu + "Generar voces de Axo (desde el guion)", priority = 40)]
    public static void GenerarVoces()
    {
        string raizProyecto = Path.GetDirectoryName(Application.dataPath);
        string script = Path.Combine(raizProyecto, "Herramientas", "GenerarVocesAxo.ps1");
        if (!File.Exists(script))
        {
            EditorUtility.DisplayDialog("Vecindario VR", "No se encontró " + script, "OK");
            return;
        }

        var info = new ProcessStartInfo("powershell.exe",
            $"-NoProfile -ExecutionPolicy Bypass -File \"{script}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WorkingDirectory = raizProyecto
        };

        try
        {
            EditorUtility.DisplayProgressBar("Vecindario VR", "Generando voces de Axo...", 0.5f);
            using (Process p = Process.Start(info))
            {
                string salida = p.StandardOutput.ReadToEnd();
                string errores = p.StandardError.ReadToEnd();
                p.WaitForExit();
                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
                GuionAxo.Cargar(true);

                if (p.ExitCode != 0 || !string.IsNullOrEmpty(errores))
                    Debug.LogWarning("[Vecindario VR] Voces de Axo:\n" + salida + "\n" + errores);
                else
                    Debug.Log("[Vecindario VR] Voces de Axo:\n" + salida);

                string[] lineas = salida.Trim().Split('\n');
                string resumen = lineas[lineas.Length - 1];
                EditorUtility.DisplayDialog("Vecindario VR", "Voces generadas.\n\n" + resumen, "OK");
            }
        }
        catch (System.Exception ex)
        {
            EditorUtility.ClearProgressBar();
            EditorUtility.DisplayDialog("Vecindario VR", "No se pudieron generar las voces:\n" + ex.Message, "OK");
        }
    }

    // ------------------------------------------------------------------
    // Letreros
    // ------------------------------------------------------------------

    /// <summary>Letrero con postes; 'pos' es un punto del suelo. Hereda la escala de 'padre'.</summary>
    internal static Letrero CrearLetrero(Transform padre, Vector3 pos, Quaternion rot, int numero,
        Material matPoste, Material matTablero)
    {
        GameObject go = new GameObject("Letrero");
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(pos, rot);
        Letrero letrero = go.AddComponent<Letrero>();
        letrero.numeroEstacion = numero;

        foreach (float x in new[] { -0.78f, 0.78f })
            S.Primitiva(PrimitiveType.Cylinder, "Poste", go.transform, go.transform.TransformPoint(new Vector3(x, 1.1f, 0.05f)),
                rot, new Vector3(0.07f, 1.1f, 0.07f), matPoste);

        S.Primitiva(PrimitiveType.Cube, "Tablero", go.transform, go.transform.TransformPoint(new Vector3(0f, 1.75f, 0f)),
            rot, new Vector3(1.7f, 1.15f, 0.06f), matTablero);

        letrero.titulo = Texto3D(go.transform, "Titulo", new Vector3(0f, 2.18f, -0.04f), new Vector2(1.55f, 0.24f),
            0.5f, 1.6f, TextAlignmentOptions.Center, new Color(1f, 0.92f, 0.55f), true);
        letrero.cuerpo = Texto3D(go.transform, "Texto", new Vector3(0f, 1.66f, -0.04f), new Vector2(1.52f, 0.82f),
            0.35f, 1.0f, TextAlignmentOptions.TopLeft, Color.white, false);

        letrero.Refrescar();
        return letrero;
    }

    private static TextMeshPro Texto3D(Transform padre, string nombre, Vector3 local, Vector2 tam, float min, float max,
        TextAlignmentOptions alineacion, Color color, bool negrita)
    {
        GameObject go = new GameObject(nombre);
        go.transform.SetParent(padre, false);
        go.transform.localPosition = local;
        go.transform.localRotation = Quaternion.identity;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.rectTransform.sizeDelta = tam;
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
        t.alignment = alineacion;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.Normal;
        if (negrita) t.fontStyle = FontStyles.Bold;
        return t;
    }

    private static XRGrabInteractable BuscarAgarrable(Transform raiz, string nombre)
    {
        foreach (XRGrabInteractable g in raiz.GetComponentsInChildren<XRGrabInteractable>(true))
            if (g.name == nombre) return g;
        return null;
    }
}
