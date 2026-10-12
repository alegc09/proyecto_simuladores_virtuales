using UnityEngine;
using UnityEngine.SceneManagement;

public class MenuSystem : MonoBehaviour
{
    public void Jugar()
    {
     SceneManager.LoadScene("Vecindario"); 
    }

    public void Creditos()
    {
        SceneManager.LoadScene("Creditos");
    }
    public void Instrucciones()
    {
        SceneManager.LoadScene("Instrucciones");
    }
    public void Salir()
    {
        Debug.Log("Saliendo del Juego...");
        Application.Quit();
    }

    void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        Time.timeScale = 1f;
    }
}