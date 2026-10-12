using UnityEngine;
using UnityEngine.SceneManagement; // Esta línea es fundamental para cambiar escenas

public class GestorEscenas : MonoBehaviour
{
    // Esta función es la que llamará tu botón
    public void CambiarEscena(string nombreDeTuEscena)
    {
        SceneManager.LoadScene(nombreDeTuEscena);
    }
}