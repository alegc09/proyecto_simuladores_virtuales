using System.Collections.Generic;
using System.Reflection;
using System.Text;
using Unity.XR.CoreUtils.Editor;
using UnityEditor;
using UnityEngine;
using S = VecindarioVRSetup;

/// <summary>
/// Menú "Vecindario VR > Revisar validación XR": muestra (y escribe en la consola) las reglas de
/// Project Validation que fallan (XR Plug-in Management, OpenXR, XR Interaction Toolkit) y corrige
/// las que tienen arreglo automático seguro (equivale al botón "Fix" de esa ventana, pero sin tocar
/// el manejo de entrada del proyecto).
/// </summary>
public static class VecindarioValidacionXR
{
    [MenuItem(S.Menu + "Revisar validación XR (Project Validation)", priority = 30)]
    public static void Revisar()
    {
        List<BuildValidationRule> fallas = ReglasQueFallan(out BuildTargetGroup grupo);
        if (fallas == null)
        {
            EditorUtility.DisplayDialog("Vecindario VR", "No pude leer las reglas de Project Validation.", "OK");
            return;
        }

        var corregibles = new List<BuildValidationRule>();
        var manuales = new List<BuildValidationRule>();
        foreach (BuildValidationRule r in fallas)
        {
            bool tocaEntrada = (r.Message ?? "").ToLowerInvariant().Contains("input handling");
            if (r.FixIt != null && r.FixItAutomatic && !tocaEntrada) corregibles.Add(r);
            else manuales.Add(r);
        }

        Debug.Log("[Vecindario VR] Validación XR (" + grupo + ") antes de corregir:\n" + Describir(fallas));

        if (corregibles.Count > 0) BuildValidator.FixIssues(corregibles, "Vecindario VR: corrigiendo validación XR");
        AssetDatabase.SaveAssets();

        List<BuildValidationRule> restantes = ReglasQueFallan(out _) ?? new List<BuildValidationRule>();
        Debug.Log("[Vecindario VR] Validación XR después de corregir (" + restantes.Count + " pendientes):\n" +
                  Describir(restantes));

        EditorUtility.DisplayDialog("Vecindario VR",
            $"Reglas que fallaban: {fallas.Count}\nCorregidas automáticamente: {fallas.Count - restantes.Count}\n" +
            $"Pendientes: {restantes.Count}\n\n" +
            (restantes.Count > 0 ? Describir(restantes, 6) + "\n" : "") +
            "El detalle quedó en la consola.", "OK");
    }

    private static List<BuildValidationRule> ReglasQueFallan(out BuildTargetGroup grupo)
    {
        grupo = BuildPipeline.GetBuildTargetGroup(EditorUserBuildSettings.activeBuildTarget);
        PropertyInfo prop = typeof(BuildValidator).GetProperty("PlatformRules", BindingFlags.NonPublic | BindingFlags.Static);
        if (prop == null) return null;
        var reglas = prop.GetValue(null) as Dictionary<BuildTargetGroup, List<BuildValidationRule>>;
        if (reglas == null) return null;

        var fallas = new List<BuildValidationRule>();
        if (!reglas.TryGetValue(grupo, out List<BuildValidationRule> lista)) return fallas;
        foreach (BuildValidationRule r in lista)
        {
            try
            {
                if (r.IsRuleEnabled != null && !r.IsRuleEnabled()) continue;
                if (r.CheckPredicate != null && !r.CheckPredicate()) fallas.Add(r);
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[Vecindario VR] Regla de validación con error: " + r.Message + " — " + ex.Message);
            }
        }
        return fallas;
    }

    private static string Describir(List<BuildValidationRule> reglas, int maximo = int.MaxValue)
    {
        var sb = new StringBuilder();
        int i = 0;
        foreach (BuildValidationRule r in reglas)
        {
            if (i++ >= maximo) { sb.AppendLine($"... y {reglas.Count - maximo} más"); break; }
            sb.Append(r.Error ? "• [Error] " : "• [Aviso] ");
            sb.Append(string.IsNullOrEmpty(r.Category) ? "" : r.Category + ": ");
            sb.AppendLine(r.Message);
            if (!string.IsNullOrEmpty(r.FixItMessage)) sb.AppendLine("    Arreglo: " + r.FixItMessage);
        }
        return sb.ToString();
    }
}
