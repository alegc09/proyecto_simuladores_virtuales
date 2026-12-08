using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > 11. Corregir árboles, perritos y Lara".
///   • Árboles: apaga las partículas de hojas que caen (a la escala del vecindario se veían como objetos
///     enormes volando por el mapa).
///   • Perritos: los vuelve a crear a todos con la misma animación de caminar (antes, cada perrito nuevo
///     reemplazaba la animación y los anteriores se quedaban sin ella, deslizándose sin mover las patas).
///   • Lara: material sin el mapa de metal/suavidad (la hacía verse metálica y con manchas brillantes).
/// </summary>
public static class VecindarioCorregir2
{
    private const string RutaMatLara = "Assets/lara-croft-lara-croft-t-pose-3d-model/Lara_Walking.mat";

    [MenuItem(S.Menu + "11. Corregir árboles, perritos y Lara", priority = 11)]
    public static void Corregir()
    {
        var informe = new List<string>();
        var avisos = new List<string>();
        Undo.SetCurrentGroupName("Corregir árboles, perritos y Lara");
        int grupo = Undo.GetCurrentGroup();

        // --- Árboles ---
        int sistemas = 0;
        GameObject ampliado = S.BuscarPorNombre("Vecindario ampliado");
        Transform arboles = ampliado != null ? ampliado.transform.Find("Arboles") : null;
        if (arboles != null)
            foreach (Transform a in arboles)
                sistemas += VecindarioAmpliar.ApagarParticulas(a.gameObject);
        informe.Add($"• Árboles: {sistemas} sistemas de partículas (hojas que caen) apagados.");

        // --- Perritos ---
        var perros = S.TodosLosObjetos()
            .Where(t => t.GetComponent<MascotaSigue>() != null ||
                        (t.name.StartsWith("Perrito") && t.GetComponentInChildren<Animator>(true) != null &&
                         t.parent != null && t.GetComponent<NPCCaminante>() != null))
            .Select(t => t.gameObject).Distinct().ToList();
        int rehechos = 0;
        foreach (GameObject viejo in perros)
        {
            Transform padre = viejo.transform.parent;
            string nombre = viejo.name;
            MascotaSigue ms = viejo.GetComponent<MascotaSigue>();
            NPCCaminante nc = viejo.GetComponent<NPCCaminante>();
            GameObject dueno = ms != null && ms.dueno != null ? ms.dueno.gameObject : null;
            Vector3 desplazamiento = ms != null ? ms.desplazamiento : Vector3.zero;
            Vector3[] puntos = nc != null ? nc.puntos : null;
            int indice = nc != null ? nc.indiceInicial : 0;
            int hermano = viejo.transform.GetSiblingIndex();

            GameObject perro = VecindarioModelosNuevos.CrearPerro(padre, avisos);
            if (perro == null) break;
            Undo.RegisterCreatedObjectUndo(perro, "Perrito");
            perro.name = nombre;
            var tmp = new List<string>();
            VecindarioModelosNuevos.ConfigurarPaseo(perro, dueno, puntos,
                puntos != null ? indice - puntos.Length / 2 : 0, tmp);
            MascotaSigue nuevo = perro.GetComponent<MascotaSigue>();
            if (nuevo != null && ms != null) nuevo.desplazamiento = desplazamiento;
            perro.transform.SetSiblingIndex(hermano);
            Undo.DestroyObjectImmediate(viejo);
            rehechos++;
        }
        informe.Add($"• Perritos: {rehechos} rehechos con la animación de caminar en bucle.");

        // --- Lara ---
        Material m = AssetDatabase.LoadAssetAtPath<Material>(RutaMatLara);
        if (m != null)
        {
            Undo.RecordObject(m, "Material de Lara");
            m.SetTexture("_MetallicGlossMap", null);
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.DisableKeyword("_METALLICGLOSSMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 0.3f);
            m.SetColor("_BaseColor", Color.white);
            EditorUtility.SetDirty(m);
            informe.Add("• Lara: material sin metal/brillo (solo color y relieve).");
        }
        else avisos.Add($"• No encontré el material de Lara ({RutaMatLara}).");

        AssetDatabase.SaveAssets();
        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        string texto = string.Join("\n", informe) + (avisos.Count == 0 ? "" : "\n\nAVISOS:\n" + string.Join("\n", avisos));
        Debug.Log("[Vecindario VR] Corrección 2:\n" + texto);
        EditorUtility.DisplayDialog("Vecindario VR", texto + "\n\nGuarda la escena (Ctrl+S).", "OK");
    }
}
