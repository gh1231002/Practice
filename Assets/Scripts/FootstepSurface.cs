using UnityEngine;

/// <summary>
/// 일반 바닥 오브젝트의 발소리 재질을 지정하는 컴포넌트
/// Terrain 오브젝트에는 사용하지 않는다.
/// </summary>
public class FootstepSurface : MonoBehaviour
{
    [Header("발소리 재질")]
    [SerializeField] PlayerFootStepType surfaceType;

    public PlayerFootStepType SurfaceType => surfaceType;
}
