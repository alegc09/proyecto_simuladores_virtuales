using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 4. Cambiar a eco-bus":
///  • Reemplaza el camión de basura que da vueltas por el mapa (SeguidorRuta) por un autobús de energía
///    renovable que sigue la misma ruta. El camión se desactiva (no se borra) y el de la estación 7 no se toca.
///  • Rehace la estación 8: el autobús espera en la parada; al pararse en la plataforma el jugador sube,
///    el autobús lo lleva de regreso a la bienvenida (ruta calculada rodeando casas) y Axo explica sus beneficios.
/// Usa el prefab del autobús seleccionado en la ventana Project (se recuerda para la próxima vez).
/// Sin prefab, arma un autobús sencillo con figuras para poder probar.
/// </summary>
public static class VecindarioEcoBusSetup
{
    private const float K = S.Escala;
    private const string PrefRutaBus = "VecindarioVR.RutaBus";
    internal const string NombreBusRuta = "Eco-bus (ruta)";
    internal const string NombreBusViaje = "Eco-bus (viaje)";
    private const string NombreActividad = "Actividad - Eco-bus";
    private const string NombreRutaViaje = "Ruta eco-bus";
    private const string NombreRegreso = "Regreso eco-bus";

    /// <summary>Medidas del autobús en metros humanos.</summary>
    private const float Largo = 11f, Ancho = 2.6f, Alto = 3.2f;

    private static List<Vector3> arboles;

    // ------------------------------------------------------------------
    // Menús
    // ------------------------------------------------------------------

    [MenuItem(S.Menu + "4. Cambiar a eco-bus (selecciona el prefab del autobús)", priority = 4)]
    public static void CambiarAEcoBus()
    {
        GameObject prefab = PrefabSeleccionado();
        if (prefab != null) EditorPrefs.SetString(PrefRutaBus, AssetDatabase.GetAssetPath(prefab));
        else prefab = PrefabGuardado();

        if (prefab == null && !EditorUtility.DisplayDialog("Vecindario VR",
                "No hay un prefab de autobús seleccionado.\n\nSelecciona el prefab (o el modelo .fbx) del autobús en la " +
                "ventana Project y vuelve a usar este menú.\n\n¿Quieres continuar con un autobús sencillo hecho con figuras " +
                "(para probar la animación)?", "Usar autobús sencillo", "Cancelar"))
            return;

        GameObject raizGo = S.BuscarPorNombre(VecindarioRecorridoSetup.NombreRecorrido);
        GameObject zona = S.BuscarPorNombre(S.NombreZona);
        Estacion est8 = null;
        if (raizGo != null)
            foreach (Estacion e in raizGo.GetComponentsInChildren<Estacion>(true))
                if (e.numero == 8) est8 = e;
        if (raizGo == null || zona == null || est8 == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR",
                "No encontré el recorrido ecológico, la zona de prácticas o la estación 8 en la escena abierta. " +
                "Abre Assets/Scenes/Vecindario.unity.", "OK");
            return;
        }

        Undo.SetCurrentGroupName("Cambiar a eco-bus");
        int grupo = Undo.GetCurrentGroup();
        List<Collider> temporales = S.CollidersTemporales();
        string avisos;
        try
        {
            string a1 = ReemplazarCamionDeRuta(prefab);
            Transform viejo = est8.transform.Find(NombreActividad);
            if (viejo != null) Undo.DestroyObjectImmediate(viejo.gameObject);
            string a2 = ConstruirEstacion(est8.transform, est8, raizGo.transform, zona.transform, prefab);
            string a3 = RecalcularCamino(est8, raizGo.transform, zona.transform);
            avisos = a1 + a2 + a3;
        }
        finally
        {
            S.QuitarCollidersTemporales(temporales);
            EditorUtility.ClearProgressBar();
        }

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        GameObject bus = S.BuscarPorNombre(NombreBusViaje);
        if (bus != null)
        {
            Selection.activeGameObject = bus;
            if (SceneView.lastActiveSceneView != null) SceneView.lastActiveSceneView.FrameSelected();
        }

        EditorUtility.DisplayDialog("Vecindario VR",
            "Listo:\n" +
            "• El camión que daba vueltas se cambió por el eco-bus (el camión quedó desactivado, no borrado).\n" +
            "• La estación 8 ahora tiene el autobús en la parada y el viaje de regreso con Axo.\n\n" +
            "Si el autobús avanza en reversa, usa 'Vecindario VR > Girar modelo del eco-bus 180°'.\n" +
            "Puedes mover el objeto 'Asiento' (dentro de 'Eco-bus (viaje)') para cambiar dónde va el jugador." +
            (string.IsNullOrEmpty(avisos) ? "" : "\n\nAVISOS:\n" + avisos) +
            "\n\nGuarda la escena (Ctrl+S) y presiona Play (F2 te adelanta estaciones).", "OK");
    }

    [MenuItem(S.Menu + "Girar modelo del eco-bus 180°", priority = 5)]
    public static void GirarModelo()
    {
        int n = 0;
        foreach (string nombre in new[] { NombreBusRuta, NombreBusViaje })
        {
            GameObject bus = S.BuscarPorNombre(nombre);
            Transform modelo = bus != null ? bus.transform.Find("Modelo") : null;
            if (modelo == null) continue;
            Undo.RecordObject(modelo, "Girar eco-bus");
            modelo.RotateAround(bus.transform.position, Vector3.up, 180f);
            n++;
        }
        if (n > 0) EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        else EditorUtility.DisplayDialog("Vecindario VR", "No encontré el eco-bus en la escena.", "OK");
    }

    // ------------------------------------------------------------------
    // Camión que da vueltas → eco-bus
    // ------------------------------------------------------------------

    private static string ReemplazarCamionDeRuta(GameObject prefab)
    {
        GameObject anterior = S.BuscarPorNombre(NombreBusRuta);
        if (anterior != null) Undo.DestroyObjectImmediate(anterior);

        // SeguidorRuta está en Assembly-CSharp (fuera de este ensamblado): se busca y se copia por nombre.
        MonoBehaviour camion = null;
        foreach (MonoBehaviour s in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (s != null && s.GetType().Name == "SeguidorRuta" && s.gameObject.scene.IsValid() && s.name != NombreBusRuta)
                camion = s;
        if (camion == null) return "• No encontré el camión con 'SeguidorRuta' que da vueltas; no se agregó el eco-bus de ruta.\n";

        Bounds b = S.Limites(camion.gameObject);
        GameObject raiz = new GameObject(NombreBusRuta);
        Undo.RegisterCreatedObjectUndo(raiz, "Eco-bus de ruta");
        raiz.transform.SetParent(camion.transform.parent, true);
        raiz.transform.SetPositionAndRotation(new Vector3(camion.transform.position.x, b.min.y, camion.transform.position.z),
            Quaternion.Euler(0f, camion.transform.eulerAngles.y, 0f));
        raiz.transform.localScale = Vector3.one;
        CrearModelo(prefab, raiz.transform);

        Component s2 = raiz.AddComponent(camion.GetType());
        EditorUtility.CopySerialized(camion, s2); // misma ruta, giro y tolerancia
        var so = new SerializedObject(s2);
        SerializedProperty vel = so.FindProperty("velocidad");
        if (vel != null) vel.floatValue *= 0.8f; // un poco más tranquilo que el camión
        so.ApplyModifiedPropertiesWithoutUndo();

        Undo.RecordObject(camion.gameObject, "Desactivar camión");
        camion.gameObject.SetActive(false);
        Debug.Log($"[Vecindario VR] '{camion.name}' desactivado y reemplazado por '{NombreBusRuta}'.");
        return "";
    }

    // ------------------------------------------------------------------
    // Estación 8
    // ------------------------------------------------------------------

    /// <summary>Construye la actividad de la estación 8 (también la usa el menú 3 al crear el recorrido).</summary>
    internal static string ConstruirEstacion(Transform t, Estacion est, Transform raiz, Transform zona, GameObject prefab = null)
    {
        if (prefab == null) prefab = PrefabGuardado();
        string avisos = "";
        arboles = ArbolesDelTerreno();

        foreach (string viejo in new[] { NombreBusViaje, NombreRutaViaje })
        {
            Transform v = raiz.Find(viejo);
            if (v != null) Undo.DestroyObjectImmediate(v.gameObject);
        }

        Material mVerde = S.Mat("VR_VerdeEco", new Color(0.15f, 0.6f, 0.25f), 0.5f);
        Material mVidrio = S.Mat("VR_Vidrio", new Color(0.55f, 0.75f, 0.85f), 0.9f);
        Material mMetal = S.Mat("VR_Metal", new Color(0.55f, 0.57f, 0.6f), 0.7f);
        Material mMadera = S.Mat("VR_Madera", new Color(0.5f, 0.33f, 0.17f));
        Material mPlataforma = S.Mat("VR_TeleportEntrada", new Color(0.1f, 0.85f, 0.35f), 0.5f, true);

        float alturaPueblo = S.AlturaTerreno(t.position);
        if (float.IsNaN(alturaPueblo)) alturaPueblo = t.position.y;

        EditorUtility.DisplayProgressBar("Vecindario VR", "Buscando la carretera para la parada del eco-bus...", 0.2f);
        var calles = new CaminoPorCalles(2f * K);
        Debug.Log($"[Vecindario VR] Eco-bus: superficies de carretera encontradas: {calles.CantidadSuperficies}");
        if (calles.CantidadSuperficies == 0)
            avisos += "• No encontré carreteras (Road Network de EasyRoads3D); el autobús irá rodeando obstáculos, no por la calle.\n";

        // --- Autobús estacionado en la orilla de la carretera más cercana, con la puerta (lado derecho) hacia la estación ---
        Vector3 centro = t.TransformPoint(new Vector3(0f, 0f, 3.5f));
        centro.y = S.Suelo(centro);
        Vector3 posBus = centro;
        Quaternion rotBus = Quaternion.identity;
        bool busEnCalle = calles.CantidadSuperficies > 0 && LugarEnCalle(calles, centro, 80f * K, out posBus, out rotBus);
        if (!busEnCalle && !BuscarLugarBus(centro, Plano(centro - zona.position), alturaPueblo, new HashSet<Collider>(), out posBus, out rotBus))
            avisos += "• No encontré un lugar totalmente libre para el autobús en la parada; revisa que no choque con algo.\n";

        Vector3 derecha = rotBus * Vector3.right, adelante = rotBus * Vector3.forward;
        Vector3 pp = posBus + derecha * (Ancho * 0.5f + 1.3f) * K + adelante * Largo * 0.3f * K;
        pp.y = S.Suelo(pp);
        Quaternion rotParada = Quaternion.LookRotation(-derecha); // mirando hacia el autobús

        // La estación se muda junto a la parada (la banqueta), para que flechas, faro y letrero lleven ahí.
        if (busEnCalle)
        {
            Vector3 nueva = pp + derecha * 1.5f * K;
            nueva.y = S.Suelo(nueva);
            Undo.RecordObject(t, "Mover estación 8");
            t.SetPositionAndRotation(nueva, rotParada);
            Transform letrero = t.Find("Letrero");
            if (letrero != null)
            {
                Undo.RecordObject(letrero, "Mover letrero");
                Vector3 lp = letrero.position;
                lp.y = S.Suelo(lp);
                letrero.position = lp;
            }
            Physics.SyncTransforms();
        }

        GameObject g = S.Grupo(NombreActividad, t);
        Undo.RegisterCreatedObjectUndo(g, "Estación eco-bus");

        GameObject bus = new GameObject(NombreBusViaje);
        Undo.RegisterCreatedObjectUndo(bus, "Eco-bus de viaje");
        bus.transform.SetParent(raiz, false);
        bus.transform.SetPositionAndRotation(posBus, rotBus);
        CrearModelo(prefab, bus.transform);

        // Asiento: cerca del frente, en el piso del autobús, mirando hacia adelante.
        GameObject asiento = S.Grupo("Asiento", bus.transform);
        asiento.transform.localPosition = new Vector3(0f, 0.75f * K, Largo * 0.22f * K);
        asiento.transform.localRotation = Quaternion.identity;
        // Los modelos descargados suelen no tener interior (desde adentro se ven transparentes): armarlo.
        string errorInterior = VecindarioEcoBusInterior.Crear(bus.transform);
        if (errorInterior != null) Debug.LogWarning("[Vecindario VR] " + errorInterior);

        // --- Plataforma junto a la puerta delantera ---
        GameObject plataforma = new GameObject("Plataforma eco-bus");
        plataforma.transform.SetParent(g.transform, false);
        plataforma.transform.SetPositionAndRotation(pp, rotParada);
        BoxCollider trigger = plataforma.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1f, 0f);
        trigger.size = new Vector3(1.6f, 2f, 1.6f);
        S.PlataformaVisual(plataforma.transform, pp, rotParada, mPlataforma);

        // --- Refugio de la parada, detrás de la plataforma ---
        Vector3 pr = pp - (rotParada * Vector3.forward) * 1.6f * K;
        pr.y = S.Suelo(pr);
        Caja(g.transform, pr, rotParada, "Techo", 0f, 2.4f, 0f, new Vector3(3.2f, 0.1f, 1.5f), mVerde);
        Caja(g.transform, pr, rotParada, "Pared", 0f, 1.2f, -0.65f, new Vector3(3.2f, 2.4f, 0.06f), mVidrio);
        Caja(g.transform, pr, rotParada, "Poste izq", -1.55f, 1.2f, 0.7f, new Vector3(0.08f, 2.4f, 0.08f), mMetal);
        Caja(g.transform, pr, rotParada, "Poste der", 1.55f, 1.2f, 0.7f, new Vector3(0.08f, 2.4f, 0.08f), mMetal);
        Caja(g.transform, pr, rotParada, "Banca", 0f, 0.45f, -0.35f, new Vector3(2.4f, 0.08f, 0.45f), mMadera);
        Caja(g.transform, pr, rotParada, "Panel solar", 0f, 2.5f, 0f, new Vector3(2.8f, 0.04f, 1.2f),
            S.Mat("VR_PanelSolar", new Color(0.08f, 0.12f, 0.3f), 0.9f));
        S.Etiqueta(g.transform, "<color=#7CFF7C><b>ECO-BUS</b></color>\n<size=60%>Súbete a la plataforma</size>",
            pr + Vector3.up * 2.95f * K + rotParada * Vector3.forward * 0.6f * K, Quaternion.LookRotation(-(rotParada * Vector3.forward)));

        // --- Llegada: el autobús se estaciona en la carretera más cercana al punto donde empieza el jugador ---
        Transform regreso = raiz.Find(NombreRegreso);
        if (regreso == null)
        {
            regreso = new GameObject(NombreRegreso).transform;
            Undo.RegisterCreatedObjectUndo(regreso.gameObject, "Regreso eco-bus");
            regreso.SetParent(raiz, false);
        }
        Undo.RecordObject(regreso, "Regreso eco-bus");
        Vector3 frenteMesa = S.EnSuelo(zona, new Vector3(0f, 0f, -2.3f));
        Vector3 destino = InicioJugador(out Vector3 inicio) ? inicio : frenteMesa;
        Vector3 posLlegada = destino;
        Quaternion rotLlegada = Quaternion.identity;
        bool llegadaEnCalle = calles.CantidadSuperficies > 0 && LugarEnCalle(calles, destino, 80f * K, out posLlegada, out rotLlegada);
        if (llegadaEnCalle)
        {
            // El jugador baja a la banqueta, junto a la puerta, mirando hacia la bienvenida.
            Vector3 bajada = posLlegada + (rotLlegada * Vector3.right) * (Ancho * 0.5f + 1.5f) * K +
                             (rotLlegada * Vector3.forward) * Largo * 0.3f * K;
            bajada.y = S.Suelo(bajada);
            regreso.SetPositionAndRotation(bajada, Quaternion.LookRotation(Plano(destino - bajada)));
        }
        else
        {
            regreso.SetPositionAndRotation(frenteMesa, zona.rotation);
            if (!BuscarLugarBus(regreso.position, -Plano(zona.forward), alturaPueblo, new HashSet<Collider>(), out posLlegada,
                    out rotLlegada))
                avisos += "• No encontré un lugar totalmente libre para que el autobús se estacione en la bienvenida.\n";
        }

        // --- Ruta del viaje ---
        EditorUtility.DisplayProgressBar("Vecindario VR", "Calculando la ruta del eco-bus por la carretera...", 0.5f);
        Vector3 dirLlegada = rotLlegada * Vector3.forward;
        Vector3 salida = posBus + adelante * Largo * 0.7f * K;
        Vector3 aproximacion = posLlegada - dirLlegada * Largo * 0.9f * K;
        List<Vector3> medio = null;

        if (busEnCalle && llegadaEnCalle)
        {
            if (!calles.EsCalle(salida) && calles.MasCercana(salida, 10f * K, out Vector3 s2)) salida = s2;
            if (!calles.EsCalle(aproximacion) && calles.MasCercana(aproximacion, 10f * K, out Vector3 a2)) aproximacion = a2;
            salida.y = AlturaCalle(calles, salida);
            aproximacion.y = AlturaCalle(calles, aproximacion);

            // Sin vueltas en U: se bloquea la calle detrás del autobús al salir y delante de él al llegar.
            float radioBloqueo = Largo * 1.6f * K, margen = Largo * 0.2f * K;
            bool Prohibida(Vector3 p) =>
                ((p - posBus).sqrMagnitude < radioBloqueo * radioBloqueo && Vector3.Dot(p - posBus, adelante) < -margen) ||
                ((p - posLlegada).sqrMagnitude < radioBloqueo * radioBloqueo && Vector3.Dot(p - posLlegada, dirLlegada) > margen);

            medio = calles.Buscar(salida, aproximacion, Prohibida) ?? calles.Buscar(salida, aproximacion);
            if (medio != null) medio = CarrilDerecho(calles, salida, medio, aproximacion);
            else avisos += "• No encontré un camino por la carretera entre la parada y la bienvenida.\n";
        }

        if (medio == null)
        {
            salida.y = S.Suelo(salida);
            aproximacion.y = S.Suelo(aproximacion);
            foreach (float holgura in new[] { 1.2f, 0.7f })
            {
                var buscador = new CaminosRecorrido(2f * K, holgura * K, 3f * K, alturaPueblo, 0.8f * K, new HashSet<Collider>(),
                    (c, m) => HayArbol(c, m));
                medio = buscador.Buscar(salida, aproximacion);
                if (medio != null) break;
            }
            if (medio == null)
            {
                medio = new List<Vector3>();
                avisos += "• Tampoco encontré un camino libre fuera de la calle; el autobús irá en línea recta.\n";
            }
        }

        var puntos = new List<Vector3> { salida };
        puntos.AddRange(medio);
        puntos.Add(aproximacion);
        puntos.Add(posLlegada);

        GameObject rutaGo = S.Grupo(NombreRutaViaje, raiz);
        Undo.RegisterCreatedObjectUndo(rutaGo, "Ruta eco-bus");
        var ruta = new List<Transform>();
        for (int i = 0; i < puntos.Count; i++)
        {
            GameObject p = S.Grupo(i == puntos.Count - 1 ? "Llegada" : $"Punto {i + 1}", rutaGo.transform);
            p.transform.position = puntos[i];
            if (i == puntos.Count - 1) p.transform.rotation = rotLlegada;
            ruta.Add(p.transform);
        }

        // --- Componente del viaje ---
        ViajeEcoBus viaje = g.AddComponent<ViajeEcoBus>();
        viaje.estacion = est;
        viaje.bus = bus.transform;
        viaje.plataforma = trigger;
        viaje.asiento = asiento.transform;
        viaje.puntoBajada = regreso;
        viaje.ruta = ruta.ToArray();
        viaje.velocidadMaxima = 9f * K;

        AudioClip bocina = AssetDatabase.LoadAssetAtPath<AudioClip>(S.RutaAlarma);
        if (bocina != null)
        {
            AudioSource timbre = bus.AddComponent<AudioSource>();
            timbre.clip = bocina;
            timbre.playOnAwake = false;
            timbre.spatialBlend = 0.5f;
            timbre.volume = 0.35f;
            timbre.pitch = 1.3f; // más agudo: timbre de autobús
            viaje.timbre = timbre;
        }

        Debug.Log($"[Vecindario VR] Eco-bus: parada en {posBus} (en calle: {busEnCalle}), llegada en {posLlegada} " +
                  $"(en calle: {llegadaEnCalle}), ruta con {puntos.Count} puntos.");
        return avisos;
    }

    /// <summary>Dónde empieza el jugador (XR Origin activo, o el ajolote si no hay VR).</summary>
    private static bool InicioJugador(out Vector3 pos)
    {
        foreach (Unity.XR.CoreUtils.XROrigin xr in Object.FindObjectsByType<Unity.XR.CoreUtils.XROrigin>(FindObjectsSortMode.None))
        {
            pos = xr.transform.position;
            return true;
        }
        foreach (CharacterController cc in Object.FindObjectsByType<CharacterController>(FindObjectsSortMode.None))
        {
            if (cc.GetComponent("JugadorAjolote") == null) continue;
            pos = cc.transform.position;
            return true;
        }
        pos = Vector3.zero;
        return false;
    }

    /// <summary>
    /// Lugar para estacionar el autobús en la carretera más cercana a 'objetivo': pegado a la orilla de ese lado,
    /// alineado con la calle y con su lado derecho (la puerta) hacia el objetivo.
    /// </summary>
    private static bool LugarEnCalle(CaminoPorCalles calles, Vector3 objetivo, float radio, out Vector3 pos, out Quaternion rot)
    {
        pos = objetivo;
        rot = Quaternion.identity;
        if (!calles.MasCercana(objetivo, radio, out Vector3 pc)) return false;

        Vector3 dir = calles.Direccion(pc);
        calles.Bordes(pc, dir, out float izq, out float der, 25f * K);
        Vector3 derecha = new Vector3(dir.z, 0f, -dir.x);
        Vector3 medio = pc + derecha * ((der - izq) * 0.5f);
        float mitadCalle = (izq + der) * 0.5f;
        if (Vector3.Dot(derecha, objetivo - medio) < 0f)
        {
            dir = -dir;
            derecha = -derecha;
        }
        pos = medio + derecha * Mathf.Max(0f, mitadCalle - (Ancho * 0.5f + 0.4f) * K);
        pos.y = AlturaCalle(calles, pos);
        rot = Quaternion.LookRotation(dir);
        return true;
    }

    /// <summary>Recorre los puntos intermedios hacia el carril derecho (como se maneja en México), sin salirse de la calle.</summary>
    private static List<Vector3> CarrilDerecho(CaminoPorCalles calles, Vector3 inicio, List<Vector3> medio, Vector3 fin)
    {
        var todos = new List<Vector3> { inicio };
        todos.AddRange(medio);
        todos.Add(fin);
        var salida = new List<Vector3>();
        for (int i = 1; i < todos.Count - 1; i++)
        {
            Vector3 dir = Plano(todos[i + 1] - todos[i - 1]);
            Vector3 derecha = new Vector3(dir.z, 0f, -dir.x);
            calles.Bordes(todos[i], dir, out float izq, out float der, 25f * K);
            Vector3 centroCalle = todos[i] + derecha * ((der - izq) * 0.5f);
            float carril = Mathf.Clamp((izq + der) * 0.5f - (Ancho * 0.5f + 0.4f) * K, 0f, 1.8f * K);
            Vector3 p = centroCalle + derecha * carril;
            if (!calles.EsCalle(p)) p = todos[i];
            p.y = AlturaCalle(calles, p);
            salida.Add(p);
        }
        return salida;
    }

    private static float AlturaCalle(CaminoPorCalles calles, Vector3 p)
    {
        float h = calles.AlturaEn(p);
        return float.IsNaN(h) ? S.Suelo(p) : h;
    }

    /// <summary>
    /// Recalcula el camino de flechas desde la estación anterior hasta 'est' (cuando la estación se movió).
    /// </summary>
    internal static string RecalcularCamino(Estacion est, Transform raiz, Transform zona)
    {
        Estacion anterior = null;
        foreach (Estacion e in raiz.GetComponentsInChildren<Estacion>(true))
            if (e.numero == est.numero - 1) anterior = e;
        if (anterior == null) return "";

        Physics.SyncTransforms();
        float alturaPueblo = S.AlturaTerreno(zona.position);
        if (float.IsNaN(alturaPueblo)) alturaPueblo = zona.position.y;
        var propios = new HashSet<Collider>(raiz.GetComponentsInChildren<Collider>(true));
        propios.UnionWith(zona.GetComponentsInChildren<Collider>(true));
        if (arboles == null) arboles = ArbolesDelTerreno();
        var buscador = new CaminosRecorrido(1.5f * K, 0.5f * K, 2f * K, alturaPueblo, 0.8f * K, propios, (c, m) => HayArbol(c, m));
        List<Vector3> puntos = buscador.Buscar(anterior.transform.position, est.transform.position);

        Transform caminos = raiz.Find("Caminos");
        if (caminos == null)
        {
            caminos = S.Grupo("Caminos", raiz).transform;
            Undo.RegisterCreatedObjectUndo(caminos.gameObject, "Caminos");
        }
        Transform viejo = caminos.Find($"Camino {est.numero}");
        if (viejo != null) Undo.DestroyObjectImmediate(viejo.gameObject);

        Undo.RecordObject(est, "Camino estación");
        if (puntos == null)
        {
            est.caminoDesdeAnterior = new Transform[0];
            return $"• Sin camino libre hacia la estación {est.numero}; sus flechas irán en línea recta.\n";
        }
        GameObject tramo = S.Grupo($"Camino {est.numero}", caminos);
        Undo.RegisterCreatedObjectUndo(tramo, "Camino estación");
        var lista = new List<Transform>();
        for (int k = 0; k < puntos.Count; k++)
        {
            GameObject p = S.Grupo($"Punto {k + 1}", tramo.transform);
            p.transform.position = puntos[k];
            lista.Add(p.transform);
        }
        est.caminoDesdeAnterior = lista.ToArray();
        EditorUtility.SetDirty(est);
        return "";
    }

    // ------------------------------------------------------------------
    // Piezas
    // ------------------------------------------------------------------

    /// <summary>
    /// Busca dónde estacionar el autobús cerca de 'objetivo', con su lado derecho (la puerta) hacia él.
    /// 'preferida' es la dirección (desde el objetivo) en la que se prueba primero.
    /// </summary>
    private static bool BuscarLugarBus(Vector3 objetivo, Vector3 preferida, float alturaPueblo, HashSet<Collider> ignorar,
        out Vector3 pos, out Quaternion rot)
    {
        Vector3 mitad = new Vector3(Ancho * 0.5f + 0.4f, Alto * 0.5f, Largo * 0.5f + 0.8f) * K;
        float angBase = Mathf.Atan2(preferida.x, preferida.z) * Mathf.Rad2Deg;
        foreach (float d in new[] { 4.5f, 5.5f, 6.5f, 8f, 10f, 12f, 14f })
        {
            for (int i = 0; i < 24; i++)
            {
                float ang = angBase + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 15f;
                Vector3 dir = Quaternion.Euler(0f, ang, 0f) * Vector3.forward;
                Vector3 c = objetivo + dir * d * K;
                c.y = S.Suelo(c);
                Quaternion r = Quaternion.LookRotation(Quaternion.Euler(0f, 90f, 0f) * dir); // derecha = -dir
                if (!S.TerrenoParejo(c, mitad, r, alturaPueblo, 0.6f * K)) continue;
                if (!S.Despejado(c, mitad, r, ignorar)) continue;
                if (HayArbol(c, mitad, r)) continue;
                pos = c;
                rot = r;
                return true;
            }
        }
        Vector3 f = objetivo + preferida * 6f * K;
        f.y = S.Suelo(f);
        pos = f;
        rot = Quaternion.LookRotation(Quaternion.Euler(0f, 90f, 0f) * preferida);
        return false;
    }

    /// <summary>Pone el modelo del autobús (o uno de figuras) como hijo "Modelo", mirando a +Z, con la base en el origen.</summary>
    private static void CrearModelo(GameObject prefab, Transform raiz)
    {
        GameObject modelo;
        if (prefab != null)
        {
            modelo = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            if (PrefabUtility.IsPartOfPrefabInstance(modelo))
                PrefabUtility.UnpackPrefabInstance(modelo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (MonoBehaviour mb in modelo.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(mb);
            foreach (Rigidbody rb in modelo.GetComponentsInChildren<Rigidbody>(true)) Object.DestroyImmediate(rb);
            foreach (Collider c in modelo.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            foreach (Camera c in modelo.GetComponentsInChildren<Camera>(true)) Object.DestroyImmediate(c.gameObject);
            foreach (Light l in modelo.GetComponentsInChildren<Light>(true)) Object.DestroyImmediate(l);
        }
        else
        {
            modelo = BusDeFiguras();
        }
        modelo.name = "Modelo";

        // Alinear y escalar en el espacio de la raíz (sin rotación) y luego acomodarlo.
        Quaternion rotRaiz = raiz.rotation;
        modelo.transform.SetParent(raiz, false);
        raiz.rotation = Quaternion.identity;
        modelo.transform.localPosition = Vector3.zero;

        Bounds b = S.Limites(modelo);
        if (b.size.x > b.size.z * 1.15f) // el modelo es largo en X: girarlo para que el frente quede en +Z
        {
            modelo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f) * modelo.transform.localRotation;
            b = S.Limites(modelo);
        }
        float largoActual = Mathf.Max(b.size.x, b.size.z);
        if (largoActual > 0.0001f) modelo.transform.localScale *= Largo * K / largoActual;
        b = S.Limites(modelo);
        modelo.transform.position += raiz.position - new Vector3(b.center.x, b.min.y, b.center.z);

        raiz.rotation = rotRaiz;
    }

    /// <summary>Autobús sencillo hecho con figuras: verde, con ventanas, llantas y paneles solares.</summary>
    private static GameObject BusDeFiguras()
    {
        Material verde = S.Mat("VR_VerdeEco", new Color(0.15f, 0.6f, 0.25f), 0.5f);
        Material blanco = S.Mat("VR_BusBlanco", new Color(0.92f, 0.94f, 0.92f), 0.5f);
        Material vidrio = S.Mat("VR_BusVentana", new Color(0.12f, 0.2f, 0.28f), 0.95f);
        Material llanta = S.Mat("VR_BusLlanta", new Color(0.08f, 0.08f, 0.08f), 0.2f);
        Material panel = S.Mat("VR_PanelSolar", new Color(0.08f, 0.12f, 0.3f), 0.9f);

        GameObject raiz = new GameObject("Bus de figuras");
        void Pieza(PrimitiveType tipo, string n, Vector3 pos, Vector3 escala, Material m, Vector3 euler = default)
        {
            GameObject go = GameObject.CreatePrimitive(tipo);
            go.name = n;
            go.transform.SetParent(raiz.transform, false);
            go.transform.localPosition = pos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = escala;
            go.GetComponent<Renderer>().sharedMaterial = m;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        Pieza(PrimitiveType.Cube, "Carroceria baja", new Vector3(0f, 1.0f, 0f), new Vector3(Ancho, 1.3f, Largo), verde);
        Pieza(PrimitiveType.Cube, "Carroceria alta", new Vector3(0f, 2.45f, 0f), new Vector3(Ancho, 1.6f, Largo), blanco);
        Pieza(PrimitiveType.Cube, "Ventanas izq", new Vector3(-Ancho * 0.5f - 0.01f, 2.3f, -0.4f), new Vector3(0.02f, 0.9f, Largo - 2.2f), vidrio);
        Pieza(PrimitiveType.Cube, "Ventanas der", new Vector3(Ancho * 0.5f + 0.01f, 2.3f, -0.4f), new Vector3(0.02f, 0.9f, Largo - 2.2f), vidrio);
        Pieza(PrimitiveType.Cube, "Parabrisas", new Vector3(0f, 2.1f, Largo * 0.5f + 0.01f), new Vector3(Ancho - 0.3f, 1.5f, 0.02f), vidrio);
        Pieza(PrimitiveType.Cube, "Puerta", new Vector3(Ancho * 0.5f + 0.02f, 1.6f, Largo * 0.3f), new Vector3(0.02f, 2.4f, 1.1f), vidrio);
        foreach (float z in new[] { -Largo * 0.32f, Largo * 0.32f })
            foreach (float x in new[] { -Ancho * 0.5f, Ancho * 0.5f })
                Pieza(PrimitiveType.Cylinder, "Llanta", new Vector3(x, 0.5f, z), new Vector3(1f, 0.15f, 1f), llanta, new Vector3(0f, 0f, 90f));
        for (int i = 0; i < 4; i++)
            Pieza(PrimitiveType.Cube, "Panel solar", new Vector3(0f, Alto + 0.08f, -Largo * 0.36f + i * Largo * 0.22f),
                new Vector3(Ancho - 0.4f, 0.06f, Largo * 0.19f), panel, new Vector3(-6f, 0f, 0f));
        return raiz;
    }

    /// <summary>Primitiva en coordenadas (m humanos) relativas a una base en el suelo.</summary>
    private static void Caja(Transform padre, Vector3 baseSuelo, Quaternion rot, string nombre, float x, float y, float z,
        Vector3 tam, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = nombre;
        go.transform.SetParent(padre, false);
        go.transform.SetPositionAndRotation(baseSuelo + rot * new Vector3(x, y, z) * K, rot);
        Vector3 s = padre.lossyScale;
        go.transform.localScale = new Vector3(tam.x * K / s.x, tam.y * K / s.y, tam.z * K / s.z);
        go.GetComponent<Renderer>().sharedMaterial = mat;
    }

    private static Vector3 Plano(Vector3 v) => S.Plano(v);

    private static List<Vector3> ArbolesDelTerreno()
    {
        var lista = new List<Vector3>();
        foreach (Terrain t in Terrain.activeTerrains)
        {
            Vector3 tp = t.transform.position, tam = t.terrainData.size;
            foreach (TreeInstance ti in t.terrainData.treeInstances) lista.Add(tp + Vector3.Scale(ti.position, tam));
        }
        return lista;
    }

    /// <summary>Función "¿hay un árbol del terreno en este cuadro?" para los buscadores de caminos.</summary>
    internal static System.Func<Vector3, Vector3, bool> DetectorArboles()
    {
        arboles = ArbolesDelTerreno();
        return (c, m) => HayArbol(c, m);
    }

    private static bool HayArbol(Vector3 centro, Vector3 mitad) => HayArbol(centro, mitad, Quaternion.identity);

    private static bool HayArbol(Vector3 centro, Vector3 mitad, Quaternion rot)
    {
        Quaternion inv = Quaternion.Inverse(rot);
        foreach (Vector3 a in arboles)
        {
            Vector3 loc = inv * (a - centro);
            if (Mathf.Abs(loc.x) < mitad.x && Mathf.Abs(loc.z) < mitad.z) return true;
        }
        return false;
    }

    private static GameObject PrefabSeleccionado()
    {
        foreach (Object o in Selection.objects)
            if (o is GameObject go && EditorUtility.IsPersistent(go)) return go;
        return null;
    }

    private static GameObject PrefabGuardado()
    {
        string ruta = EditorPrefs.GetString(PrefRutaBus, "");
        return string.IsNullOrEmpty(ruta) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
    }
}
