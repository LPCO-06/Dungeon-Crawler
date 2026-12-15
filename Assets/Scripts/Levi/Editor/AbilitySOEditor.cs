using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(AbilitySO))]
public class AbilitySOEditor : Editor
{
    private SerializedProperty deliveriesProp;
    private SerializedProperty onCastEffectsProp;
    private SerializedProperty onHitEffectsProp;

    private static List<Type> deliveryTypes;
    private static List<Type> effectTypes;

    private void OnEnable()
    {
        deliveriesProp = serializedObject.FindProperty("deliveries");
        onCastEffectsProp = serializedObject.FindProperty("onCastEffects");
        onHitEffectsProp = serializedObject.FindProperty("onHitEffects");

        deliveryTypes ??= GetConcreteSubclasses(typeof(AbilityDelivery));
        effectTypes ??= GetConcreteSubclasses(typeof(AbilityEffect));
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        AbilitySO ability = (AbilitySO)target;

        if (!ability.IsModular)
        {
            EditorGUILayout.HelpBox(
                "This Ability still uses Legacy fields. Click below to convert it to the new Modular Blueprint.",
                MessageType.Info);

            if (GUILayout.Button("Migrate Legacy Fields to Modular", GUILayout.Height(26)))
            {
                Undo.RecordObject(ability, "Migrate Ability to Modular");
                ability.MigrateLegacyToModular();
                EditorUtility.SetDirty(ability);
                serializedObject.Update();
            }
            EditorGUILayout.Space(6);
        }

        DrawPropertiesExcluding(serializedObject, "m_Script", "deliveries", "onCastEffects", "onHitEffects");

        EditorGUILayout.Space(8);
        DrawModularList("Deliveries (How it targets / moves)", deliveriesProp, deliveryTypes, "+ Add Delivery");
        EditorGUILayout.Space(6);
        DrawModularList("On-Cast Effects (Applied to Caster)", onCastEffectsProp, effectTypes, "+ Add Cast Effect");
        EditorGUILayout.Space(6);
        DrawModularList("On-Hit Effects (Applied to Targets)", onHitEffectsProp, effectTypes, "+ Add Hit Effect");

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawModularList(string header, SerializedProperty listProp, List<Type> availableTypes, string addLabel)
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        EditorGUILayout.LabelField(header, EditorStyles.boldLabel);

        if (GUILayout.Button(addLabel, GUILayout.Width(140)))
        {
            ShowTypeMenu(listProp, availableTypes);
        }
        EditorGUILayout.EndHorizontal();

        if (listProp.arraySize == 0)
        {
            EditorGUILayout.LabelField("None", EditorStyles.miniLabel);
        }

        for (int i = 0; i < listProp.arraySize; i++)
        {
            SerializedProperty element = listProp.GetArrayElementAtIndex(i);
            string typeName = GetFriendlyTypeName(element.managedReferenceFullTypename);

            EditorGUILayout.BeginVertical(GUI.skin.box);
            EditorGUILayout.BeginHorizontal();
            element.isExpanded = EditorGUILayout.Foldout(element.isExpanded, typeName, true, EditorStyles.foldoutHeader);

            if (GUILayout.Button("×", GUILayout.Width(24)))
            {
                listProp.DeleteArrayElementAtIndex(i);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                break;
            }
            EditorGUILayout.EndHorizontal();

            if (element.isExpanded)
            {
                EditorGUI.indentLevel++;
                SerializedProperty child = element.Copy();
                SerializedProperty end = element.GetEndProperty();
                bool enterChildren = true;
                while (child.NextVisible(enterChildren) && !SerializedProperty.EqualContents(child, end))
                {
                    enterChildren = false;
                    EditorGUILayout.PropertyField(child, true);
                }
                EditorGUI.indentLevel--;
            }

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndVertical();
    }

    private void ShowTypeMenu(SerializedProperty listProp, List<Type> types)
    {
        GenericMenu menu = new GenericMenu();
        foreach (Type t in types)
        {
            string label = ObjectNames.NicifyVariableName(t.Name);
            menu.AddItem(new GUIContent(label), false, () =>
            {
                serializedObject.Update();
                int idx = listProp.arraySize;
                listProp.InsertArrayElementAtIndex(idx);
                SerializedProperty newElem = listProp.GetArrayElementAtIndex(idx);
                newElem.managedReferenceValue = Activator.CreateInstance(t);
                newElem.isExpanded = true;
                serializedObject.ApplyModifiedProperties();
            });
        }
        menu.ShowAsContext();
    }

    private static List<Type> GetConcreteSubclasses(Type baseType)
    {
        return TypeCache.GetTypesDerivedFrom(baseType)
            .Where(t => !t.IsAbstract && !t.IsGenericType)
            .OrderBy(t => t.Name)
            .ToList();
    }

    private static string GetFriendlyTypeName(string fullTypename)
    {
        if (string.IsNullOrEmpty(fullTypename)) return "Null";
        int spaceIdx = fullTypename.IndexOf(' ');
        string raw = spaceIdx >= 0 ? fullTypename.Substring(spaceIdx + 1) : fullTypename;
        int dotIdx = raw.LastIndexOf('.');
        string shortName = dotIdx >= 0 ? raw.Substring(dotIdx + 1) : raw;
        return ObjectNames.NicifyVariableName(shortName);
    }
}
