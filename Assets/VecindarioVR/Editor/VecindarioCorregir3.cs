using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using S = VecindarioVRSetup;
using M = VecindarioModelosNuevos;

/// <summary>
/// Menú "Vecindario VR > 12. Corregir viento de los árboles y cambiar a Lara".
///   • Árboles nuevos: se les quita "Batching Static". El shader de Realistic Tree mueve las ramas con viento
///     según la posición de cada vértice; con static batching las mallas se combinan en coordenadas del mundo
///     y el viento las desplaza por todo el mapa.
///   • NPCs de Lara: se reemplazan por otros personajes (Frieren y NPC_Walk), en el mismo lugar del circuito.
/// </summary>
public static class VecindarioCorregir3
{
    [MenuItem(S.Menu + "12. Corregir viento de los árboles y cambiar a Lara", priority = 12)]
    public static void Corregir()
    {
        var informe = new List<string>();
        Undo.SetCurrentGroupName("Corregir árboles y Lara");
        int grupo = Undo.GetCurrentGroup();

        // --- Árboles ---
        int arboles = 0;
        GameObject ampliado = S.BuscarPorNombre("Vecindario ampliado");
        Transform contenedor = ampliado != null ? ampliado.transform.Find("Arboles") : null;
        if (contenedor != null)
        {
            foreach (Transform a in contenedor)
            {
                foreach (Transform t in a.GetComponentsInChildren<Transform>(true))
                {
                    Undo.RecordObject(t.gameObject, "Quitar static");
                    GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
                }
                arboles++;
            }
        }
        informe.Add($"• Árboles: {arboles} sin static batching (el viento ya no los mueve de lugar).");

        // --- Lara → otros NPCs ---
        var reemplazos = new[] { ("Assets/Frieren_Walking.fbx", "Frieren_Walking", "Frieren"),
                                 ("Assets/NPC_Walk.fbx", "NPC_Walk", "Caminando") };
        List<NPCCaminante> laras = Object.FindObjectsByType<NPCCaminante>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(c => c.name.Contains("Lara") || c.GetComponentsInChildren<Transform>(true).Any(t => t.name.StartsWith("Lara")))
            .ToList();
        int k = 0;
        foreach (NPCCaminante vieja in laras)
        {
            var (ruta, ctrlNombre, etiqueta) = reemplazos[k % reemplazos.Length];
            GameObject modelo = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
            var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"{M.CarpetaPersonajes}/{ctrlNombre}.controller");
            if (modelo == null || ctrl == null)
            {
                informe.Add($"• No encontré {ruta} o su animación; {vieja.name} se quedó igual.");
                continue;
            }
            Transform padre = vieja.transform.parent;
            string nombre = $"NPC {etiqueta} (antes {vieja.name.Replace("NPC ", "")})";
            GameObject npc = M.CrearPersona(padre, nombre, modelo, ctrl, M.AlturaPersona * S.Escala);
            Undo.RegisterCreatedObjectUndo(npc, "NPC");
            NPCCaminante cam = npc.AddComponent<NPCCaminante>();
            cam.puntos = vieja.puntos;
            cam.velocidad = vieja.velocidad;
            cam.velocidadGiro = vieja.velocidadGiro;
            cam.velocidadAnimacion = vieja.velocidadAnimacion;
            cam.indiceInicial = vieja.indiceInicial;
            cam.margenVehiculos = vieja.margenVehiculos;
            npc.transform.SetPositionAndRotation(vieja.transform.position, vieja.transform.rotation);
            npc.transform.SetSiblingIndex(vieja.transform.GetSiblingIndex());

            // Si algún perrito seguía a Lara, ahora sigue al nuevo.
            foreach (MascotaSigue ms in Object.FindObjectsByType<MascotaSigue>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (ms.dueno == vieja.transform)
                {
                    Undo.RecordObject(ms, "Dueño");
                    ms.dueno = npc.transform;
                }

            informe.Add($"• {vieja.name} → {nombre}.");
            Undo.DestroyObjectImmediate(vieja.gameObject);
            k++;
        }
        if (laras.Count == 0) informe.Add("• No encontré NPCs de Lara en la escena.");

        Undo.CollapseUndoOperations(grupo);
        EditorSceneManager.MarkSceneDirty(SceneManager.GetActiveScene());
        string texto = string.Join("\n", informe);
        Debug.Log("[Vecindario VR] Corrección 3:\n" + texto);
        EditorUtility.DisplayDialog("Vecindario VR", texto + "\n\nGuarda la escena (Ctrl+S).", "OK");
    }
}
