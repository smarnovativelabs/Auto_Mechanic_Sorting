using UnityEngine;
namespace LabSorting.UI
{
    [RequireComponent(typeof(UnityEngine.UI.Text))]
    public sealed class VersionLabel:MonoBehaviour
    {void Awake(){var text=GetComponent<UnityEngine.UI.Text>();text.text="v"+Application.version;text.raycastTarget=false;}}
}
