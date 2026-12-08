using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;
using M = VecindarioModelosNuevos;

/// <summary>
/// Menú "Vecindario VR > 10. Ampliar: más casas, autos, NPCs, perritos y árboles".
///   • 10 casas más junto a las calles, alternando la casa low poly y las del HousePack (House1…House9,
///     del mismo tamaño que las de la escena y con el frente hacia la calle).
///   • Autos (Virtus, Skyline, Verso) estacionados a un lado de 6 de esas casas.
///   • 5 NPCs más caminando por el circuito de banquetas (dos de ellos con un perrito) y 2 saludando
///     frente a casas nuevas.
///   • Árboles (Realistic Tree, URP) solo sobre el pasto del terreno, lejos de calles, casas, estaciones
///     y caminos.
/// Todo queda dentro de "Vecindario ampliado"; volver a usar el menú lo reemplaza.
/// </summary>
public static class VecindarioAmpliar
{
    private const string NombreRaiz = "Vecindario ampliado";
    private const float K = S.Escala;
    private const int CantidadCasas = 10;
    private const int CantidadArboles = 150;
    private const string CarpetaHousePack = "Assets/HousePack/Perfabs";
    private const string CarpetaArboles = "Assets/Realistic Tree/Prefabs/URP";

    private static readonly (string ruta, float largo)[] Autos =
    {
        ("Assets/2021_volkswagen_virtus_1.6_msi_highline.glb", 4.48f),
        ("Assets/nissan-skyline-gt-r-r34-speed/source/Nissan Skyline GT-R (R34) Speed.glb", 4.6f),
        ("Assets/toyota_verso_s_ractis.glb", 4.0f),
    };
    private static readonly int[] CasasConAuto = { 0, 1, 3, 4, 6, 8 };
    private static readonly int[] CasasConSaludo = { 2, 7 };

    private class TipoCasa
    {
        public string nombre;
        public GameObject prefab;
        public Vector3 escala;     // escala de la instancia (si es del HousePack: la misma que en la escena)
        public float altura;       // si escala == 0: escalar a esta altura
        public float giro;         // giro para que el frente quede en -Z local
        public float mitadAncho, mitadFondo, alto;
    }

    [MenuItem(S.Menu + "10. Ampliar: más casas, autos, NPCs, perritos y árboles", priority = 10)]
    public static void Ampliar()
    {
        var informe = new List<string>();
        var avisos = new List<string>();

        Undo.SetCurrentGroupName("Vecindario ampliado");
        int grupo = Undo.GetCurrentGroup();
        GameObject viejo = S.BuscarPorNombre(NombreRaiz);
        if (viejo != null) Undo.DestroyObjectImmediate(viejo);
        GameObject raiz = new GameObject(NombreRaiz);
        Undo.RegisterCreatedObjectUndo(raiz, "Vecindario ampliado");
        Transform casas = S.Grupo("Casas", raiz.transform).transform;
        Transform autos = S.Grupo("Autos", raiz.transform).transform;
        Transform npcs = S.Grupo("NPCs", raiz.transform).transform;
        Transform arboles = S.Grupo("Arboles", raiz.transform).transform;

        List<Collider> temporales = S.CollidersTemporales();
        try
        {
            var calles = new CaminoPorCalles(2f * K);
            if (calles.CantidadSuperficies == 0)
            {
                EditorUtility.DisplayDialog("Vecindario VR", "No encontré las calles (\"Road Network\").", "OK");
                return;
            }
            List<(Vector3 p, float r)> evitar = Evitar();

            EditorUtility.DisplayProgressBar("Vecindario VR", "Buscando lotes junto a las calles...", 0.1f);
            List<GameObject> nuevas = ColocarCasas(casas, autos, calles, evitar, informe, avisos);
            S.QuitarCollidersTemporales(temporales);
            temporales = S.CollidersTemporales();

            EditorUtility.DisplayProgressBar("Vecindario VR", "NPCs y perritos...", 0.5f);
            ColocarNPCs(npcs, nuevas, calles, informe, avisos);

            EditorUtility.DisplayProgressBar("Vecindario VR", "Árboles sobre el pasto...", 0.7f);
            ColocarArboles(arboles, calles, Evitar(), informe, avisos);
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
        Debug.Log("[Vecindario VR] Vecindario ampliado:\n" + texto);
        EditorUtility.DisplayDialog("Vecindario VR", texto + "\n\nGuarda la escena (Ctrl+S).", "OK");
    }

    /// <summary>Lo que debe quedar libre: estaciones, caminos, circuito de NPCs y lo agregado antes.</summary>
    private static List<(Vector3 p, float r)> Evitar()
    {
        List<(Vector3 p, float r)> lista = M.PuntosAEvitar(null);
        foreach (string nombre in new[] { "Modelos nuevos", NombreRaiz })
        {
            GameObject g = S.BuscarPorNombre(nombre);
            if (g == null) continue;
            foreach (Animator a in g.GetComponentsInChildren<Animator>(true))
                if (a.GetComponentInParent<NPCCaminante>() == null && a.GetComponentInParent<MascotaSigue>() == null)
                    lista.Add((a.transform.position, 6f * K)); // NPCs quietos
            Transform auto = g.transform.Find("Auto");
            if (auto != null) lista.Add((auto.position, 4f * K));
        }
        return lista;
    }

    // ------------------------------------------------------------------
    // Casas y autos
    // ------------------------------------------------------------------

    private static List<TipoCasa> TiposDeCasa(CaminoPorCalles calles, List<string> avisos)
    {
        List<Transform> enEscena = S.TodosLosObjetos().Where(t => t.gameObject.activeInHierarchy && S.EsCasa(t)).ToList();
        float alturaMediana = enEscena.Select(c => S.Limites(c.gameObject).size.y).OrderBy(h => h)
            .DefaultIfEmpty(10f * K).ElementAt(enEscena.Count / 2);

        var tipos = new List<TipoCasa>();
        GameObject lowPoly = AssetDatabase.LoadAssetAtPath<GameObject>(M.RutaCasa);
        if (lowPoly != null) tipos.Add(new TipoCasa { nombre = "low poly", prefab = lowPoly, altura = alturaMediana, giro = 0f });
        else avisos.Add("• No encontré la casa low poly.");

        // Casas del HousePack: tamaño y frente tomados de la misma casa en la escena.
        for (int n = 1; n <= 9; n++)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{CarpetaHousePack}/House{n}.prefab");
            if (prefab == null) continue;
            Transform esc = enEscena.FirstOrDefault(t => t.name == $"House{n}" &&
                                                         PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject) == prefab);
            var tipo = new TipoCasa { nombre = $"House{n}", prefab = prefab, altura = alturaMediana, giro = 0f };
            if (esc != null)
            {
                tipo.escala = esc.lossyScale;
                Bounds b = S.Limites(esc.gameObject);
                if (calles.MasCercana(b.center, 40f * K, out Vector3 calle))
                {
                    Vector3 local = Quaternion.Inverse(esc.rotation) * (calle - b.center);
                    local.y = 0f;
                    Vector3 eje = Mathf.Abs(local.x) > Mathf.Abs(local.z)
                        ? new Vector3(Mathf.Sign(local.x), 0f, 0f)
                        : new Vector3(0f, 0f, Mathf.Sign(local.z));
                    tipo.giro = Vector3.SignedAngle(eje, Vector3.back, Vector3.up);
                }
            }
            tipos.Add(tipo);
        }
        return tipos;
    }

    private static GameObject CrearCasa(TipoCasa t, Transform padre, string nombre)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(t.prefab);
        if (t.escala != Vector3.zero) inst.transform.localScale = t.escala;
        GameObject casa = M.Envolver(nombre, padre, inst, t.giro,
            b => t.escala != Vector3.zero ? 1f : t.altura / Mathf.Max(0.0001f, b.size.y));
        M.QuitarColliders(casa);
        foreach (MeshFilter mf in casa.GetComponentsInChildren<MeshFilter>(true))
            if (mf.sharedMesh != null) mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
        M.Estatico(casa);
        return casa;
    }

    private static List<GameObject> ColocarCasas(Transform padreCasas, Transform padreAutos, CaminoPorCalles calles,
        List<(Vector3 p, float r)> evitar, List<string> informe, List<string> avisos)
    {
        var nuevas = new List<GameObject>();
        List<TipoCasa> tipos = TiposDeCasa(calles, avisos);
        if (tipos.Count == 0) return nuevas;

        // Medir cada tipo.
        foreach (TipoCasa t in tipos)
        {
            GameObject m = CrearCasa(t, padreCasas, "temp");
            Bounds b = S.Limites(m);
            t.mitadAncho = b.size.x * 0.5f;
            t.mitadFondo = b.size.z * 0.5f;
            t.alto = b.size.y;
            Object.DestroyImmediate(m);
        }

        // Autos: armarlos ya para conocer su ancho.
        var listaAutos = new List<GameObject>();
        for (int i = 0; i < CasasConAuto.Length; i++)
        {
            var (ruta, largo) = Autos[i % Autos.Length];
            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            if (modelo == null)
            {
                if (i < Autos.Length) avisos.Add($"• No encontré el auto {ruta}.");
                continue;
            }
            listaAutos.Add(CrearAuto(modelo, padreAutos, $"Auto {i + 1} ({Path.GetFileNameWithoutExtension(ruta)})", largo));
        }
        float anchoAuto = listaAutos.Count > 0 ? listaAutos.Max(a => S.Limites(a).size.x) : 0f;

        // Puntos de calle (semillas) por todo el mapa.
        List<Transform> existentes = S.TodosLosObjetos().Where(t => t.gameObject.activeInHierarchy && S.EsCasa(t)).ToList();
        var centros = existentes.Select(t => S.Limites(t.gameObject).center).ToList();
        Vector3 centro = M.CentroPueblo();
        var semillas = new List<(Vector3 p, Vector3 dir, float izq, float der)>();
        foreach (Terrain ter in Terrain.activeTerrains)
        {
            Vector3 tp = ter.transform.position, tam = ter.terrainData.size;
            for (float x = tp.x; x <= tp.x + tam.x; x += 5f * K)
                for (float z = tp.z; z <= tp.z + tam.z; z += 5f * K)
                {
                    var p = new Vector3(x, 0f, z);
                    if (!calles.EsCalle(p)) continue;
                    p.y = calles.AlturaEn(p);
                    Vector3 dir = calles.Direccion(p);
                    calles.Bordes(p, dir, out float izq, out float der, 25f * K);
                    semillas.Add((p, dir, izq, der));
                }
        }
        semillas = semillas.OrderBy(s => M.Plana(s.p - centro)).ToList();

        int numero = existentes.Select(t => int.Parse(System.Text.RegularExpressions.Regex.Match(t.name, @"\d+").Value))
            .DefaultIfEmpty(0).Max() + 1;
        List<float> alturas = existentes.Select(c => S.AlturaTerreno(c.position)).Where(h => !float.IsNaN(h))
            .OrderBy(h => h).ToList();
        float alturaPueblo = alturas.Count > 0 ? alturas[alturas.Count / 2] : centro.y;
        var vacio = new HashSet<Collider>();
        int iHousePack = 0;
        int autoSiguiente = 0;
        var lowPoly = tipos.FirstOrDefault(t => t.nombre == "low poly");
        var housePack = tipos.Where(t => t != lowPoly).ToList();

        for (int i = 0; i < CantidadCasas; i++)
        {
            // Alternar: low poly, HousePack, low poly, HousePack...
            TipoCasa t = (i % 2 == 0 && lowPoly != null) || housePack.Count == 0 ? lowPoly : housePack[iHousePack++ % housePack.Count];
            bool conAuto = CasasConAuto.Contains(i) && autoSiguiente < listaAutos.Count;
            float margen = conAuto ? anchoAuto + 1.5f * K : 1f * K;
            float radio = Mathf.Max(t.mitadAncho + margen, t.mitadFondo);
            float separacion = radio * 1.5f + 4f * K;

            bool puesta = false;
            foreach (var s in semillas)
            {
                Vector3 derecha = new Vector3(s.dir.z, 0f, -s.dir.x);
                foreach (var (lado, holgura) in new[] { (1, 0f), (-1, 0f), (1, 3f), (-1, 3f) })
                {
                    Vector3 hacia = derecha * lado;
                    Vector3 c = s.p + hacia * ((lado > 0 ? s.der : s.izq) + (M.HolguraCalle + holgura) * K + t.mitadFondo);
                    if (centros.Any(o => M.Plana(o - c) < separacion)) continue;
                    Quaternion rot = Quaternion.LookRotation(hacia);
                    if (!M.LoteLibre(calles, c, rot, new Vector2(t.mitadAncho + margen, t.mitadFondo + 1f * K), t.alto,
                            alturaPueblo, evitar, vacio))
                        continue;

                    GameObject casa = CrearCasa(t, padreCasas, $"House{numero++}");
                    casa.transform.SetPositionAndRotation(
                        new Vector3(c.x, M.AlturaMinima(c, rot, t.mitadAncho, t.mitadFondo), c.z), rot);
                    Physics.SyncTransforms();
                    nuevas.Add(casa);
                    centros.Add(c);
                    string extra = "";
                    if (conAuto && Estacionar(listaAutos[autoSiguiente], casa, t, calles, vacio))
                    {
                        extra = $", con {listaAutos[autoSiguiente].name} a un lado";
                        autoSiguiente++;
                    }
                    informe.Add($"• {casa.name} ({t.nombre}) en ({c.x:0}, {c.z:0}){extra}.");
                    puesta = true;
                    break;
                }
                if (puesta) break;
            }
            if (!puesta) avisos.Add($"• No encontré más lotes libres para la casa {i + 1} ({t.nombre}).");
        }
        // Autos que no se pudieron estacionar.
        for (int i = autoSiguiente; i < listaAutos.Count; i++)
        {
            Object.DestroyImmediate(listaAutos[i]);
            avisos.Add("• Un auto no se colocó por falta de lugar junto a las casas.");
        }
        return nuevas;
    }

    private static GameObject CrearAuto(GameObject modelo, Transform padre, string nombre, float largo)
    {
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(modelo);
        Bounds b0 = S.Limites(inst);
        float giro = b0.size.x > b0.size.z ? 90f : 0f;
        GameObject auto = M.Envolver(nombre, padre, inst, giro, b => largo * K / Mathf.Max(b.size.x, b.size.z));
        M.QuitarColliders(auto);
        Bounds ba = S.Limites(auto);
        BoxCollider box = auto.AddComponent<BoxCollider>();
        box.center = ba.center;
        box.size = ba.size;
        M.Estatico(auto);
        auto.SetActive(false); // hasta que se estacione
        return auto;
    }

    private static bool Estacionar(GameObject auto, GameObject casa, TipoCasa t, CaminoPorCalles calles, HashSet<Collider> vacio)
    {
        auto.SetActive(true);
        Vector3 tam = S.Limites(auto).size;
        Vector3 hc = casa.transform.position;
        Vector3 derecha = casa.transform.right, aCalle = -casa.transform.forward;
        foreach (int s in new[] { 1, -1 })
        {
            Vector3 c = hc + derecha * s * (t.mitadAncho + 1.2f * K + tam.x * 0.5f) +
                        aCalle * (t.mitadFondo - tam.z * 0.5f + 0.5f * K);
            Quaternion rot = Quaternion.LookRotation(aCalle);
            float h = S.AlturaTerreno(c);
            c.y = float.IsNaN(h) ? S.Suelo(c) : h;
            if (calles.EsCalle(c)) continue;
            auto.SetActive(false);
            bool libre = S.Despejado(c, tam * 0.5f, rot, vacio);
            auto.SetActive(true);
            if (!libre) continue;
            auto.transform.SetPositionAndRotation(new Vector3(c.x, M.AlturaMinima(c, rot, tam.x * 0.5f, tam.z * 0.5f), c.z), rot);
            Physics.SyncTransforms();
            return true;
        }
        auto.SetActive(false);
        return false;
    }

    // ------------------------------------------------------------------
    // NPCs y perritos
    // ------------------------------------------------------------------

    private static void ColocarNPCs(Transform padre, List<GameObject> nuevas, CaminoPorCalles calles,
        List<string> informe, List<string> avisos)
    {
        GameObject npcsViejos = S.BuscarPorNombre(VecindarioNPCs.NombreRaiz);
        NPCCaminante ref0 = npcsViejos != null ? npcsViejos.GetComponentInChildren<NPCCaminante>() : null;
        if (ref0 == null)
        {
            GameObject mn = S.BuscarPorNombre("Modelos nuevos");
            ref0 = mn != null ? mn.GetComponentInChildren<NPCCaminante>() : null;
        }
        Vector3[] puntos = ref0 != null ? ref0.puntos : VecindarioNPCs.Circuito(out _)?.ToArray();
        if (puntos == null || puntos.Length < 4)
        {
            avisos.Add("• No encontré el circuito de banquetas para los NPCs.");
            return;
        }
        int baseIndice = ref0 != null ? ref0.indiceInicial : 0;

        // (modelo, controlador, nombre, trota, con perrito, lugar en el circuito 0..1)
        var lista = new (string modelo, string ctrl, string nombre, bool trota, bool perro, float lugar)[]
        {
            ("Assets/NPC_Walk.fbx", "NPC_Walk", "NPC Paseando al perrito 2", false, true, 0.125f),
            ("Assets/Frieren_Walking.fbx", "Frieren_Walking", "NPC Frieren paseando al perrito", false, true, 0.375f),
            ("Assets/Jet_Jogging.fbx", "Jet_Jogging", "NPC Jet trotando 2", true, false, 0.625f),
            ("Assets/Frieren_Walking.fbx", "Frieren_Walking", "NPC Frieren 2", false, false, 0.875f),
            ("Assets/NPC_Walk.fbx", "NPC_Walk", "NPC Caminando 3", false, false, 0.94f),
        };
        foreach (var n in lista)
        {
            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(n.modelo);
            RuntimeAnimatorController ctrl = Controlador(n.modelo, n.ctrl);
            if (modelo == null || ctrl == null)
            {
                avisos.Add($"• {n.nombre}: no encontré {n.modelo} o su animación (usa antes los menús 7 y 8).");
                continue;
            }
            GameObject npc = M.CrearPersona(padre, n.nombre, modelo, ctrl, M.AlturaPersona * K);
            NPCCaminante cam = npc.AddComponent<NPCCaminante>();
            cam.puntos = n.trota ? M.Desplazar(puntos, -0.9f * K) : puntos;
            cam.velocidad = (n.trota ? 2.6f : 1.3f) * K;
            cam.velocidadAnimacion = (n.trota ? 2.7f : 1.35f) * K;
            cam.indiceInicial = (baseIndice + Mathf.RoundToInt(n.lugar * puntos.Length)) % puntos.Length;
            int i0 = cam.indiceInicial;
            npc.transform.SetPositionAndRotation(cam.puntos[i0],
                Quaternion.LookRotation(S.Plano(cam.puntos[(i0 + 1) % puntos.Length] - cam.puntos[i0])));
            informe.Add($"• {n.nombre}: {(n.trota ? "trota" : "camina")} por el circuito.");

            if (n.perro)
            {
                GameObject perro = M.CrearPerro(padre, avisos);
                if (perro == null) continue;
                perro.name = "Perrito de " + n.nombre.Replace("NPC ", "");
                var tmp = new List<string>();
                M.ConfigurarPaseo(perro, npc, puntos, baseIndice, tmp);
                informe.Add($"• {perro.name}: camina junto a su dueño.");
            }
        }

        // Saludando frente a algunas casas nuevas.
        string rutaSaludo = "Assets/NPC_Standing Greeting.fbx";
        RuntimeAnimatorController ctrlSaludo = Controlador(rutaSaludo, "NPC_Standing Greeting");
        GameObject modeloSaludo = AssetDatabase.LoadAssetAtPath<GameObject>(rutaSaludo);
        var vacio = new HashSet<Collider>();
        int k = 0;
        foreach (int idx in CasasConSaludo)
        {
            if (idx >= nuevas.Count || modeloSaludo == null || ctrlSaludo == null) continue;
            Transform casa = nuevas[idx].transform;
            Bounds b = S.Limites(nuevas[idx]);
            Vector3 aCalle = -casa.forward;
            float fondo = Mathf.Abs(Vector3.Dot(b.extents, new Vector3(Mathf.Abs(aCalle.x), 0f, Mathf.Abs(aCalle.z))));
            bool puesto = false;
            foreach (float lat in new[] { 0f, 2f, -2f, 4f, -4f })
            {
                Vector3 q = casa.position + aCalle * (fondo + 1.5f * K) + casa.right * lat * K;
                q.y = S.Suelo(q);
                if (calles.EsCalle(q) || !S.Despejado(q, new Vector3(0.5f, 0.9f, 0.5f) * K, Quaternion.identity, vacio)) continue;
                GameObject npc = M.CrearPersona(padre, $"NPC Saludando {++k + 1}", modeloSaludo, ctrlSaludo, M.AlturaPersona * K);
                npc.transform.SetPositionAndRotation(q, Quaternion.LookRotation(aCalle));
                informe.Add($"• {npc.name}: saluda frente a {casa.name}.");
                puesto = true;
                break;
            }
            if (!puesto) avisos.Add($"• No hubo lugar para el NPC que saluda frente a {casa.name}.");
        }
    }

    private static RuntimeAnimatorController Controlador(string modelo, string nombre)
    {
        string ruta = string.IsNullOrEmpty(nombre)
            ? Path.Combine(Path.GetDirectoryName(modelo), Path.GetFileNameWithoutExtension(modelo) + "_Caminar.controller").Replace('\\', '/')
            : $"{M.CarpetaPersonajes}/{nombre}.controller";
        return AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ruta);
    }

    // ------------------------------------------------------------------
    // Árboles
    // ------------------------------------------------------------------

    /// <summary>Apaga los sistemas de partículas (hojas que caen) que traen los árboles de Realistic Tree.</summary>
    internal static int ApagarParticulas(GameObject go)
    {
        int n = 0;
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ParticleSystem.MainModule main = ps.main;
            main.playOnAwake = false;
            ParticleSystem.EmissionModule em = ps.emission;
            em.enabled = false;
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            PrefabUtility.RecordPrefabInstancePropertyModifications(ps);
            ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
            if (r != null)
            {
                r.enabled = false;
                PrefabUtility.RecordPrefabInstancePropertyModifications(r);
            }
            n++;
        }
        return n;
    }

    internal static Bounds LimitesSinParticulas(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>().Where(r => !(r is ParticleSystemRenderer)).ToArray();
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.one * 0.1f);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    private static void ColocarArboles(Transform padre, CaminoPorCalles calles, List<(Vector3 p, float r)> evitar,
        List<string> informe, List<string> avisos)
    {
        GameObject[] especies = AssetDatabase.FindAssets("t:Prefab", new[] { CarpetaArboles })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !p.Contains("Group") && !p.Contains("Great"))
            .Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(g => g != null).ToArray();
        if (especies.Length == 0)
        {
            avisos.Add($"• No encontré árboles en {CarpetaArboles}.");
            return;
        }
        Terrain ter = Terrain.activeTerrain;
        if (ter == null)
        {
            avisos.Add("• No hay terreno para poner árboles.");
            return;
        }
        TerrainData td = ter.terrainData;
        TerrainLayer[] capas = td.terrainLayers;
        var pasto = new List<int>();
        for (int i = 0; i < capas.Length; i++)
        {
            string n = ((capas[i] != null ? capas[i].name : "") + " " +
                        (capas[i] != null && capas[i].diffuseTexture != null ? capas[i].diffuseTexture.name : "")).ToLowerInvariant();
            if (n.Contains("grass") || n.Contains("pasto") || n.Contains("cesped") || n.Contains("césped")) pasto.Add(i);
        }
        string nombresCapas = string.Join(", ", capas.Select((c, i) => $"{i}:{(c != null ? c.name : "-")}"));
        if (pasto.Count == 0)
        {
            avisos.Add($"• No encontré una capa de pasto en el terreno ({nombresCapas}); no puse árboles.");
            return;
        }
        float[,,] alfa = td.GetAlphamaps(0, 0, td.alphamapWidth, td.alphamapHeight);

        // Zona: alrededor del pueblo y sus calles (no en todo el terreno, para no gastar árboles donde nadie va).
        List<Transform> casas = S.TodosLosObjetos().Where(t => t.gameObject.activeInHierarchy && S.EsCasa(t)).ToList();
        Vector3 centro = M.CentroPueblo();
        float radio = casas.Select(c => M.Plana(c.position - centro)).DefaultIfEmpty(100f * K).Max() + 40f * K;

        var azar = new System.Random(20261208);
        var vacio = new HashSet<Collider>();
        var puestos = new List<Vector3>();
        Vector3 tp = ter.transform.position, tam = td.size;
        int intentos = 0;
        while (puestos.Count < CantidadArboles && intentos++ < 20000)
        {
            float ang = (float)azar.NextDouble() * Mathf.PI * 2f;
            float d = Mathf.Sqrt((float)azar.NextDouble()) * radio;
            Vector3 p = centro + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * d;
            float u = (p.x - tp.x) / tam.x, v = (p.z - tp.z) / tam.z;
            if (u < 0.01f || u > 0.99f || v < 0.01f || v > 0.99f) continue;

            int ax = Mathf.Clamp(Mathf.RoundToInt(u * (td.alphamapWidth - 1)), 0, td.alphamapWidth - 1);
            int az = Mathf.Clamp(Mathf.RoundToInt(v * (td.alphamapHeight - 1)), 0, td.alphamapHeight - 1);
            float pesoPasto = pasto.Sum(i => alfa[az, ax, i]);
            if (pesoPasto < 0.6f) continue;
            if (td.GetSteepness(u, v) > 22f) continue;
            if (puestos.Any(o => M.Plana(o - p) < 7f * K)) continue;
            if (evitar.Any(e => M.Plana(e.p - p) < e.r + 3f * K)) continue;
            if (calles.EsCalle(p) || Enumerable.Range(0, 8).Any(i =>
                    calles.EsCalle(p + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * 4f * K)))
                continue;
            p.y = ter.SampleHeight(p) + tp.y;
            if (!S.Despejado(p, new Vector3(2f * K, 3f * K, 2f * K), Quaternion.identity, vacio)) continue;

            GameObject especie = especies[azar.Next(especies.Length)];
            GameObject arbol = (GameObject)PrefabUtility.InstantiatePrefab(especie);
            arbol.transform.SetParent(padre, false);
            arbol.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, (float)azar.NextDouble() * 360f, 0f));
            ApagarParticulas(arbol); // hojas que caen: a esta escala se ven enormes y salen volando
            // Altura de un árbol real (7–13 m humanos) a la escala del vecindario.
            Bounds b = LimitesSinParticulas(arbol);
            float objetivo = Mathf.Lerp(7f, 13f, (float)azar.NextDouble()) * K;
            if (b.size.y > 0.001f) arbol.transform.localScale *= objetivo / b.size.y;
            b = LimitesSinParticulas(arbol);
            arbol.transform.position += Vector3.up * (p.y - b.min.y - 0.1f * K);
            if (arbol.GetComponentInChildren<Collider>() == null)
            {
                CapsuleCollider cc = arbol.AddComponent<CapsuleCollider>();
                float s = Mathf.Max(0.0001f, arbol.transform.lossyScale.y);
                cc.radius = 0.35f * K / s;
                cc.height = 4f * K / s;
                cc.center = new Vector3(0f, cc.height * 0.5f, 0f);
            }
            // Sin "static batching": el viento del shader usa la posición de cada vértice y, combinados en
            // coordenadas del mundo, los árboles se desplazan por todo el mapa.
            puestos.Add(p);
            Physics.SyncTransforms();
        }
        informe.Add($"• Árboles: {puestos.Count} sobre el pasto (capas de pasto: " +
                    string.Join(", ", pasto.Select(i => capas[i].name)) + ").");
        if (puestos.Count < CantidadArboles)
            avisos.Add($"• Solo cupieron {puestos.Count} de {CantidadArboles} árboles sobre el pasto libre.");
    }
}
