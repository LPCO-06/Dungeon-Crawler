using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

public static class LobbySkeletonGenerator
{
    [MenuItem("Tools/Dungeon Crawler/Create Lobby UI Skeleton")]
    public static void CreateLobbySkeleton()
    {
        // Ensure EventSystem exists
        if (Object.FindFirstObjectByType<EventSystem>() == null)
        {
            GameObject esGo = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            Undo.RegisterCreatedObjectUndo(esGo, "Create EventSystem");
        }

        // Create Canvas
        GameObject canvasGo = new GameObject("LobbyCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGo, "Create Lobby Canvas");
        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        // Create Lobby Panel
        GameObject panelGo = CreateUIObject("LobbyPanel", canvasGo.transform);
        RectTransform panelRect = panelGo.GetComponent<RectTransform>();
        panelRect.anchorMin = Vector2.zero;
        panelRect.anchorMax = Vector2.one;
        panelRect.offsetMin = Vector2.zero;
        panelRect.offsetMax = Vector2.zero;
        panelGo.AddComponent<Image>().color = new Color(0.1f, 0.1f, 0.1f, 0.85f);

        VerticalLayoutGroup layout = panelGo.AddComponent<VerticalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 16f;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        // Room Code InputField
        TMP_InputField roomInput = CreateInputField("RoomCodeInput", panelGo.transform, "Enter Room Code...");

        // Class Buttons Container (7 buttons)
        GameObject classesRow = CreateUIObject("ClassButtonsRow", panelGo.transform);
        RectTransform rowRect = classesRow.GetComponent<RectTransform>();
        rowRect.sizeDelta = new Vector2(1200, 60);
        HorizontalLayoutGroup rowLayout = classesRow.AddComponent<HorizontalLayoutGroup>();
        rowLayout.childAlignment = TextAnchor.MiddleCenter;
        rowLayout.spacing = 10f;
        rowLayout.childControlWidth = false;
        rowLayout.childControlHeight = false;

        Button[] classButtons = new Button[7];
        for (int i = 0; i < 7; i++)
        {
            classButtons[i] = CreateButton($"ClassButton_{i + 1}", classesRow.transform, $"Class {i + 1}", new Vector2(150, 50));
        }

        // Start Button
        Button startButton = CreateButton("StartButton", panelGo.transform, "Start Server", new Vector2(220, 60));

        // Status Text
        TMP_Text statusText = CreateText("StatusText", panelGo.transform, "Enter room code and choose your class", new Vector2(600, 40));

        // Attach and wire MultiplayerLobbyUI
        MultiplayerLobbyUI lobbyUI = canvasGo.AddComponent<MultiplayerLobbyUI>();
        SerializedObject so = new SerializedObject(lobbyUI);
        so.FindProperty("lobbyPanel").objectReferenceValue = panelGo;
        so.FindProperty("addressOrRoomInput").objectReferenceValue = roomInput;
        so.FindProperty("startButton").objectReferenceValue = startButton;
        so.FindProperty("statusText").objectReferenceValue = statusText;

        SerializedProperty buttonsProp = so.FindProperty("classButtons");
        buttonsProp.arraySize = 7;
        for (int i = 0; i < 7; i++)
        {
            buttonsProp.GetArrayElementAtIndex(i).objectReferenceValue = classButtons[i];
        }
        so.ApplyModifiedPropertiesWithoutUndo();

        Selection.activeGameObject = canvasGo;
        Debug.Log("Created unstyled Lobby UI Skeleton.");
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static TMP_InputField CreateInputField(string name, Transform parent, string placeholder)
    {
        GameObject go = CreateUIObject(name, parent);
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(300, 50);
        go.AddComponent<Image>().color = Color.white;

        GameObject textArea = CreateUIObject("Text Area", go.transform);
        RectTransform taRect = textArea.GetComponent<RectTransform>();
        taRect.anchorMin = Vector2.zero;
        taRect.anchorMax = Vector2.one;
        taRect.offsetMin = new Vector2(10, 5);
        taRect.offsetMax = new Vector2(-10, -5);
        textArea.AddComponent<RectMask2D>();

        TMP_Text placeholderText = CreateText("Placeholder", textArea.transform, placeholder, Vector2.zero);
        StretchFull(placeholderText.rectTransform);
        placeholderText.color = new Color(0.5f, 0.5f, 0.5f, 1f);
        placeholderText.alignment = TextAlignmentOptions.MidlineLeft;

        TMP_Text textComponent = CreateText("Text", textArea.transform, "", Vector2.zero);
        StretchFull(textComponent.rectTransform);
        textComponent.color = Color.black;
        textComponent.alignment = TextAlignmentOptions.MidlineLeft;

        TMP_InputField inputField = go.AddComponent<TMP_InputField>();
        inputField.textViewport = taRect;
        inputField.textComponent = textComponent;
        inputField.placeholder = placeholderText;
        return inputField;
    }

    private static Button CreateButton(string name, Transform parent, string label, Vector2 size)
    {
        GameObject go = CreateUIObject(name, parent);
        go.GetComponent<RectTransform>().sizeDelta = size;
        go.AddComponent<Image>().color = new Color(0.85f, 0.85f, 0.85f, 1f);
        Button btn = go.AddComponent<Button>();

        TMP_Text text = CreateText("Label", go.transform, label, Vector2.zero);
        StretchFull(text.rectTransform);
        text.color = Color.black;
        text.alignment = TextAlignmentOptions.Center;

        return btn;
    }

    private static TMP_Text CreateText(string name, Transform parent, string content, Vector2 size)
    {
        GameObject go = CreateUIObject(name, parent);
        go.GetComponent<RectTransform>().sizeDelta = size;
        TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = content;
        tmp.fontSize = 20;
        tmp.color = Color.white;
        tmp.alignment = TextAlignmentOptions.Center;
        return tmp;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }
}
