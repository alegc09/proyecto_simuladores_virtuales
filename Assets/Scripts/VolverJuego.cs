using UnityEngine;
using UnityEngine.SceneManagement;

public class VolverJuego : MonoBehaviour
{
    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.R))
        {
            IrJuego();
        }
    }

    public void IrJuego()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;

        SceneManager.LoadScene("Vecindario");
    }
}
