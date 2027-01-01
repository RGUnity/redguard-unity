using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class DialogueOption : MonoBehaviour
{
    // Set in Editor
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
        print("Displaying standard");
    }
    
    public void DisplayDark()
    {
        buttonText.fontSharedMaterial = darkMaterial;
        print("Displaying dark");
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
