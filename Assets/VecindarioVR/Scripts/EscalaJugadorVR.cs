using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Interactors.Casters;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

/// <summary>
/// El vecindario está construido unas 5 veces más grande que la escala humana (casas ×5, etc.).
/// Este componente, en el XR Origin, agranda al jugador VR para que el mundo se perciba
/// con proporciones reales, y ajusta lo que XR Interaction Toolkit no escala solo:
/// alcance de rayos, arco del teletransporte, el "dedo" del poke y la gravedad.
/// (La velocidad de caminar y el radio de agarre cercano ya se ajustan solos con la escala.)
/// </summary>
[DefaultExecutionOrder(-200)]
public class EscalaJugadorVR : MonoBehaviour
{
    [Tooltip("Cuántas veces es más grande el mundo que la escala humana.")]
    public float escala = 5f;

    [Tooltip("Multiplica la velocidad al caminar (joystick y teclas WASD del simulador). 1 = paso humano normal.")]
    public float multiplicadorVelocidad = 3f;

    [Tooltip("Multiplica la gravedad por la escala para que las caídas y lanzamientos se sientan naturales.")]
    public bool escalarGravedad = true;

    private static Vector3 gravedadOriginal;
    private static bool gravedadGuardada;
    private bool aplicada;

    private void Awake()
    {
        transform.localScale = Vector3.one * escala;
        AjustarInteractores();
    }

    private void OnEnable()
    {
        if (!escalarGravedad) return;
        if (!gravedadGuardada)
        {
            gravedadOriginal = Physics.gravity;
            gravedadGuardada = true;
        }
        Physics.gravity = gravedadOriginal * escala;
    }

    private void OnDisable()
    {
        if (escalarGravedad && gravedadGuardada) Physics.gravity = gravedadOriginal;
    }

    private void AjustarInteractores()
    {
        if (aplicada) return;
        aplicada = true;

        foreach (ContinuousMoveProvider m in GetComponentsInChildren<ContinuousMoveProvider>(true))
            m.moveSpeed *= multiplicadorVelocidad; // XRI ya la multiplica por la escala del XR Origin

        XRInteractionSimulator sim = FindAnyObjectByType<XRInteractionSimulator>();
        if (sim != null)
        {
            // El simulador mueve la cabeza dentro del XR Origin (ya escalado); aquí solo se acelera el paso.
            sim.translateXSpeed *= multiplicadorVelocidad;
            sim.translateZSpeed *= multiplicadorVelocidad;
        }

        foreach (CurveInteractionCaster c in GetComponentsInChildren<CurveInteractionCaster>(true))
        {
            c.castDistance *= escala;
            c.sphereCastRadius *= escala;
        }

        foreach (XRRayInteractor r in GetComponentsInChildren<XRRayInteractor>(true))
        {
            r.maxRaycastDistance *= escala;
            r.velocity *= escala;           // arco del teletransporte (alcance ∝ v² / g)
            r.sphereCastRadius *= escala;
        }

        foreach (XRPokeInteractor p in GetComponentsInChildren<XRPokeInteractor>(true))
        {
            p.pokeDepth *= escala;
            p.pokeWidth *= escala;
            p.pokeSelectWidth *= escala;
            p.pokeHoverRadius *= escala;
        }
    }
}
