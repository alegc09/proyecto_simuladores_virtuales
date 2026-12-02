using UnityEngine;

/// <summary>
/// Estación 4 · Ahorro de energía: cada interruptor apaga una luz (Light + foco emisivo).
/// Se completa cuando todas las luces están apagadas.
/// Los botones llaman a <see cref="Apagar(int)"/> con el índice de su luz.
/// </summary>
public class ActividadInterruptores : MonoBehaviour
{
    public Estacion estacion;
    public Light[] luces;
    public Renderer[] focos;
    public Material focoApagado;

    private bool[] apagadas;
    private int restantes;

    private void Start()
    {
        apagadas = new bool[luces.Length];
        restantes = luces.Length;
    }

    public void Apagar(int indice)
    {
        if (estacion == null || estacion.Estado != EstadoEstacion.Activa) return;
        if (indice < 0 || indice >= luces.Length || apagadas[indice]) return;

        apagadas[indice] = true;
        restantes--;
        if (luces[indice] != null) luces[indice].enabled = false;
        if (indice < focos.Length && focos[indice] != null && focoApagado != null) focos[indice].sharedMaterial = focoApagado;

        estacion.NotificarProgreso();
        HUDAxo.Instancia?.MostrarEstado(restantes > 0 ? $"Luces encendidas: {restantes}" : "");
        if (restantes == 0) estacion.Completar();
    }

    private void Update()
    {
        if (estacion != null && estacion.Estado == EstadoEstacion.Activa && estacion.JugadorDentro && restantes > 0)
            HUDAxo.Instancia?.MostrarEstado($"Luces encendidas: {restantes}");
    }
}
