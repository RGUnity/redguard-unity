using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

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
        
        // Update button appearance
        foreach(DialogueOption option in dialogOptions)
        {
            if (option.gameObject == EventSystem.current.currentSelectedGameObject)
            {
                option.DisplayStandard();
            }
            else
            {
                option.DisplayDark();
            }
        }
    }

    public void SelectDialogOption(DialogueOption option)
    {
        selectedOption = option;
        EventSystem.current.SetSelectedGameObject(selectedOption.gameObject);
    }
    
    public void FinishDialogueOptionList()
    {
        // first becomes selected by default
        if (dialogOptions.Count > 0)
        {
            SelectDialogOption(dialogOptions[0]);
        }

        // Set button navigation
        for (int i = 0; i < dialogOptions.Count; i++)
        {
            var nav = dialogOptions[i].button.navigation;
            var firstButton = dialogOptions[0].button;
            var lastButton = dialogOptions[^1].button;
            var previousButton = i == 0 ? lastButton : dialogOptions[i - 1].button;
            var nextButton = i == dialogOptions.Count - 1 ? firstButton : dialogOptions[i + 1].button;
            
            print("current index: " + i);
            if (i == 0)
            {
                // first option
                print("First option: " + dialogOptions[i].gameObject.name);

                nav.selectOnUp = lastButton;
                nav.selectOnDown = nextButton;
                dialogOptions[i].button.navigation = nav;
                
            }
            else if (i == dialogOptions.Count - 1)
            {
                // last option
                print("Last option: " + dialogOptions[i].gameObject.name);
                nav.selectOnUp = previousButton;
                nav.selectOnDown = nextButton;
                dialogOptions[i].button.navigation = nav;
            }
            else
            {
                // any option between first and last
                print("Other option: " + dialogOptions[i].gameObject.name);
                
                nav.selectOnUp = previousButton;    
                nav.selectOnDown = nextButton;
                dialogOptions[i].button.navigation = nav;
            }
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
