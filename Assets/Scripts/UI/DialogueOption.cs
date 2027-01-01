using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

public class DialogueOption : MonoBehaviour
{
    // Set in Editor
    [SerializeField] public Button button;
    [SerializeField] private TMP_Text buttonText;
    [SerializeField] private CanvasGroup canvasGroup;
    [SerializeField] private Material defaultMaterial;
    [SerializeField] private Material darkMaterial;
    
    // Set at runtime
    [SerializeField] public UIManager uiManager;
    public int index;
    

    public void OnClick()
    {
        Debug.Log($"CLICKED {index}");
        uiManager.PickDialogueOption(index);
    }
    
    public void OnHover()
    {
        uiManager.SelectDialogOption(this);
    }
    
    public void SetData(string text, int index)
    {
        buttonText.text = text;
        this.index = index;
    }
    
    public void DisplayStandard()
    {
        buttonText.fontSharedMaterial = defaultMaterial;
    }
    
    public void DisplayDark()
    {
        buttonText.fontSharedMaterial = darkMaterial;
    }
    
    public void DisplayOpaque()
    {
        canvasGroup.alpha = 1;
    }

    public void DisplayTransparent()
    {
        canvasGroup.alpha = 0.7f;
    }
}
