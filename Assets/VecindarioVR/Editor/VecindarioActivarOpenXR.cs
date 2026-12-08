using System.Linq;
using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using S = VecindarioVRSetup;

/// <summary>
/// Deja el proyecto listo para visores Oculus/Meta Quest (PC o Quest Link):
///  • XR Plug-in Management con el loader de OpenXR y "Initialize XR on Startup" activado
///    (sin esto el visor nunca arranca: la cámara no sigue la cabeza y los controles no responden).
///  • Perfiles de interacción de los controles Oculus/Meta Touch activados en OpenXR
///    (sin perfil, los joysticks y botones no generan entrada y el jugador no se mueve).
/// Se ejecuta solo al abrir el proyecto si falta algo, y también desde el menú.
/// </summary>
[InitializeOnLoad]
public static class VecindarioActivarOpenXR
{
    private const string LoaderOpenXR = "UnityEngine.XR.OpenXR.OpenXRLoader";
    private const string RutaAjustes = "Assets/XR/XRGeneralSettingsPerBuildTarget.asset";

    static VecindarioActivarOpenXR()
    {
        EditorApplication.delayCall += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!EstaListo(BuildTargetGroup.Standalone)) Activar(false);
        };
    }

    [MenuItem(S.Menu + "Activar OpenXR para visores Oculus-Quest", priority = 31)]
    public static void ActivarDesdeMenu() => Activar(true);

    private static bool EstaListo(BuildTargetGroup grupo)
    {
        if (!EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                out XRGeneralSettingsPerBuildTarget porPlataforma) || porPlataforma == null) return false;
        XRGeneralSettings general = porPlataforma.SettingsForBuildTarget(grupo);
        if (general == null || !general.InitManagerOnStart || general.Manager == null) return false;
        if (!general.Manager.activeLoaders.Any(l => l != null && l.GetType().FullName == LoaderOpenXR)) return false;

        OpenXRSettings openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(grupo);
        OpenXRFeature touch = openxr != null ? openxr.GetFeature<OculusTouchControllerProfile>() : null;
        return touch != null && touch.enabled;
    }

    private static void Activar(bool mostrarDialogo)
    {
        // Solo PC (Windows): el visor se usa conectado con Quest Link / Air Link.
        var grupos = new[] { BuildTargetGroup.Standalone };

        XRGeneralSettingsPerBuildTarget porPlataforma = ObtenerOCrearAjustes();
        var informe = new System.Text.StringBuilder();

        foreach (BuildTargetGroup grupo in grupos)
        {
            if (!porPlataforma.HasSettingsForBuildTarget(grupo))
                porPlataforma.CreateDefaultSettingsForBuildTarget(grupo);
            if (!porPlataforma.HasManagerSettingsForBuildTarget(grupo))
                porPlataforma.CreateDefaultManagerSettingsForBuildTarget(grupo);

            XRGeneralSettings general = porPlataforma.SettingsForBuildTarget(grupo);
            general.InitManagerOnStart = true;
            EditorUtility.SetDirty(general);

            bool loader = XRPackageMetadataStore.AssignLoader(general.Manager, LoaderOpenXR, grupo);
            EditorUtility.SetDirty(general.Manager);

            int perfiles = 0;
            OpenXRSettings openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(grupo);
            if (openxr != null)
            {
                perfiles += Habilitar<OculusTouchControllerProfile>(openxr);
                perfiles += Habilitar<MetaQuestTouchPlusControllerProfile>(openxr);
                perfiles += Habilitar<MetaQuestTouchProControllerProfile>(openxr);
                EditorUtility.SetDirty(openxr);
            }

            informe.AppendLine($"• {grupo}: loader OpenXR {(loader ? "activo" : "NO se pudo asignar")}, " +
                               $"{perfiles} perfiles de control Touch activos.");
        }

        EditorUtility.SetDirty(porPlataforma);
        AssetDatabase.SaveAssets();
        Debug.Log("[Vecindario VR] OpenXR configurado para Oculus/Quest:\n" + informe);

        if (mostrarDialogo)
            EditorUtility.DisplayDialog("Vecindario VR",
                "OpenXR configurado:\n\n" + informe +
                "\nEn la PC con el visor, abre la app Meta Quest Link y en Ajustes > General marca " +
                "'OpenXR Runtime' como activo. Luego conecta el visor (Link/Air Link) antes de dar Play.",
                "OK");
    }

    private static int Habilitar<T>(OpenXRSettings openxr) where T : OpenXRFeature
    {
        T f = openxr.GetFeature<T>();
        if (f == null) return 0;
        f.enabled = true;
        EditorUtility.SetDirty(f);
        return 1;
    }

    private static XRGeneralSettingsPerBuildTarget ObtenerOCrearAjustes()
    {
        if (EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey,
                out XRGeneralSettingsPerBuildTarget existente) && existente != null)
            return existente;

        string guid = AssetDatabase.FindAssets("t:XRGeneralSettingsPerBuildTarget").FirstOrDefault();
        if (guid != null)
            existente = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(AssetDatabase.GUIDToAssetPath(guid));

        if (existente == null)
        {
            existente = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(existente, RutaAjustes);
        }
        EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, existente, true);
        return existente;
    }
}
