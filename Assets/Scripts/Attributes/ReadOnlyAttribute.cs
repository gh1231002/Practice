using System;
using UnityEngine;

/// <summary>
/// Inspector에서 필드를 표시하되 직접 수정할 수 없도록 읽기 전용으로 만듭니다.
/// </summary>
[AttributeUsage(AttributeTargets.Field, Inherited = true, AllowMultiple = false)]
public sealed class ReadOnlyAttribute : PropertyAttribute
{
}
