using UnityEngine;
using UnityEngine.SceneManagement;
using LabSorting.Sorting;
using LabSorting.UI;

public sealed class MechanicLabUIBridge:MonoBehaviour
{
    public SortingSession session;
    public DesignerMenus menus;
    void Start(){if(GameManager.instance)GameManager.instance.EnableLoadingScreen(false);}
    public void MainMenu(){session.Save();SceneManager.LoadScene("MainMenu");}
}
