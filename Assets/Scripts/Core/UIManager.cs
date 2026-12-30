using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class UIManager : MonoBehaviour
{

    [SerializeField] private DialogueOption optionPrefab;
    [SerializeField] private Transform optionsParent;
    [SerializeField] private TMP_Text interactionTextDisplay;
    [SerializeField] private TMP_Text subtitleTextDisplay;
    private float interactionTextTimer;
    private float subtitleTextTimer;
    [SerializeField] public UIGraphics uiGraphics;
    
    private List<DialogueOption> dialogOptions = new();
    private DialogueOption selectedOption;

    [SerializeField] bool itemIsSelected;
    [SerializeField] int pickedOption;

    public void Start()
    {
        ClearDialogueOption();
        HideInteractionText();
    }
    public void Update()
    {
        if(interactionTextTimer > 0.0f)
        {
            interactionTextTimer -= Time.deltaTime;
        }
        else
            HideInteractionText();
        if(subtitleTextTimer > 0.0f)
        {
            subtitleTextTimer -= Time.deltaTime;
        }
        else
            HideSubtitleText();

    }

    public void LinkData(LocalUIData data)
    {
        optionPrefab = data.optionPrefab;
        optionsParent =  data.optionsParent;
        interactionTextDisplay = data.interactionTextDisplay;
        subtitleTextDisplay = data.subtitleTextDisplay;
        uiGraphics = data.uiGraphics;
    }
    
    // GAMEPLAY UI

    public void ShowInteractionText(string text, float time = 0.5f)
    {
        interactionTextDisplay.text = text;
        interactionTextTimer = time;
    }

    public void HideInteractionText()
    {
        interactionTextDisplay.text = "";
    }
 
    public void ShowSubtitleText(string text, float time = 0.5f)
    {
        // text wrapping is handled by TextMeshPro; should just work
        subtitleTextDisplay.text = text;
        subtitleTextTimer = time;
    }

    public void HideSubtitleText()
    {
        subtitleTextDisplay.text = "";
    }
       
    // DIALOGUE UI
    
    public void ClearDialogueOption()
    {
        // Delete all dialogue options
        if (optionsParent.transform.childCount > 0)
        {
            for (int i = 0; i < optionsParent.transform.childCount; i++)
            {
                Transform childTransform = optionsParent.transform.GetChild(i);
                Destroy(childTransform.gameObject);
            }
        }
        dialogOptions.Clear();
        
        // Hide the dialogue options panel
        optionsParent.gameObject.SetActive(false);

        itemIsSelected = false;
    }
    
    public void AddDialogueOption(string displayText, bool greyedOut, int index)
    {
        // Spawn a new dialogue option
        var newOption = Instantiate(optionPrefab, optionsParent).GetComponent<DialogueOption>();
        newOption.uiManager = this;
        newOption.gameObject.name = displayText;
        newOption.SetData(displayText, index);
        dialogOptions.Add(newOption);
        
        // Show the dialogue options panel
        optionsParent.gameObject.SetActive(true);
        
        print("Created DialogueOption " + displayText);
    }

    public void TickDialogueOptions()
    {
        
        // Make sure one option is always selected
        if (!EventSystem.current.currentSelectedGameObject)
        {
            if (selectedOption)
            {
                EventSystem.current.SetSelectedGameObject(selectedOption.gameObject);
            }
        }

        if (EventSystem.current.currentSelectedGameObject != selectedOption?.gameObject)
        {
            selectedOption = EventSystem.current.currentSelectedGameObject?.GetComponent<DialogueOption>();
        }
        
        // Update button opacity
        foreach(DialogueOption option in dialogOptions)
        {
            if (option.gameObject == EventSystem.current.currentSelectedGameObject)
            {
                option.DisplayOpaque();
            }
            else
            {
                option.DisplayTransparent();
            }
        }
    }

    public void SelectDialogOption(DialogueOption option)
    {
        selectedOption = option;
        EventSystem.current.SetSelectedGameObject(selectedOption.gameObject);
    }
    
    public void SelectDefaultOption()
    {
        if (dialogOptions.Count > 0)
        {
            SelectDialogOption(dialogOptions[0]);
        }
    }
    
    public void PickDialogueOption(int index)
    {
        Debug.LogWarning("Dialogue actions are not yet implemented");
        itemIsSelected = true;
        pickedOption = index;
    }

    public bool DialogPicked()
    {
        return itemIsSelected;
    }
    public int getSelectedItem()
    {
        return pickedOption;
    }

    // UI GRAPHICS
    public void ShowLoadingScreen(Texture t)
    {
        uiGraphics.ShowLoadingScreen(t);
    }
    public void HideLoadingScreen()
    {
        uiGraphics.HideLoadingScreen();
    }

}
