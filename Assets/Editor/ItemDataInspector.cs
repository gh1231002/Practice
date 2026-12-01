using UnityEditor;

/// <summary>
/// ItemData와 파생 에셋의 기본 인스펙터를 유지하면서 ID 필드만 읽기 전용으로 표시합니다.
/// ID 생성과 변경은 ItemData ID 도구에서 관리합니다.
/// </summary>
[CustomEditor(typeof(ItemData), true)]
public sealed class ItemDataInspector : Editor
{
    public override void OnInspectorGUI()
    {
        // 인스펙터에서 편집된 직렬화 데이터를 표시하기 전에 갱신합니다.
        serializedObject.Update();

        SerializedProperty property = serializedObject.GetIterator();
        bool enterChildren = true;
        while (property.NextVisible(enterChildren))
        {
            enterChildren = false;

            // 스크립트 참조와 itemId는 표시하되 직접 변경할 수 없도록 비활성화합니다.
            bool isReadOnlyProperty = property.propertyPath == "itemId" || property.propertyPath == "m_Script";
            using (new EditorGUI.DisabledScope(isReadOnlyProperty))
            {
                // 나머지 필드는 자식 속성까지 포함해 기본 인스펙터처럼 그립니다.
                EditorGUILayout.PropertyField(property, true);
            }
        }

        // 인스펙터에서 변경된 나머지 필드 값을 대상 에셋에 반영합니다.
        serializedObject.ApplyModifiedProperties();
    }
}
