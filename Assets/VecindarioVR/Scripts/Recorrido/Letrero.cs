using TMPro;
using UnityEngine;

/// <summary>
/// Letrero informativo de una estación. Al iniciar toma el título y el texto del guion
/// (Resources/Axo/guion.json), así que basta con editar ese archivo para cambiarlo.
/// </summary>
public class Letrero : MonoBehaviour
{
    [Tooltip("Número de estación del guion. -1 para escribir el texto a mano.")]
    public int numeroEstacion = -1;

    public TextMeshPro titulo;
    public TextMeshPro cuerpo;

    private void Start()
    {
        Refrescar();
    }

    public void Refrescar()
    {
        if (numeroEstacion < 0) return;
        EstacionGuion e = GuionAxo.Estacion(numeroEstacion);
        if (e == null) return;
        // La bienvenida (estación 0) es la práctica: no lleva número.
        Configurar(e.numero == 0 ? e.titulo : $"{e.numero}. {e.titulo}", e.letrero);
    }

    public void Configurar(string textoTitulo, string textoCuerpo)
    {
        if (titulo != null) titulo.text = textoTitulo;
        if (cuerpo != null) cuerpo.text = textoCuerpo;
    }
}
