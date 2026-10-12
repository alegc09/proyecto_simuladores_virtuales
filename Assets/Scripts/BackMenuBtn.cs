using UnityEngine;
using UnityEngine.SceneManagement;

public class BackMenuBtn : MonoBehaviour
{
    [SerializeField] private string escenaMenu = "MenuDeInicio";

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1f;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Q))
        {
            IrAlMenu();
        }
    }

    public void IrAlMenu()
    {
        SceneManager.LoadScene(escenaMenu);
    }
}