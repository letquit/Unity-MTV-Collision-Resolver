using System;
using PrimeTween;
using UnityEngine;

/// <summary>
/// 穿透演示控制器：将 MTV 检测结果转化为三阶段事件流与可视化反馈。
/// 
/// 💡 设计定位：
///   本组件是 ColliderExtensions 的消费端示例，展示如何将纯几何查询结果
///   接入游戏表现层（相机震动）、调试层（Gizmos）与控制层（位置修正）。
///   生产环境中应将事件订阅与修正逻辑拆分到独立系统，
///   此处合并仅为演示完整性。
/// </summary>
public class PenetrationDemo : MonoBehaviour
{
    #region Fields

    /// <summary>参与穿透检测的障碍物层级掩码。</summary>
    public LayerMask obstacleLayers;
    
    /// <summary>Gizmos 中 MTV 向量的绘制颜色。</summary>
    public Color mtvColor = Color.yellow;
    
    /// <summary>是否自动应用修正向量到 transform.position。</summary>
    public bool autoResolve = true;
    
    /// <summary>
    /// 修正模式切换：
    /// true  = 渐进修正，每帧只应用 correction 的 5%，视觉上平滑但可能残留轻微重叠
    /// false = 即时修正，单帧完整应用 MTV，物理上精确但可能出现抖动/瞬移
    /// </summary>
    public bool smoothResolve = true;

    /// <summary>首次检测到穿透时触发，参数为当前帧的完整 MTV 向量。</summary>
    public event Action<Vector3> OnPenetrationStart;
    
    /// <summary>持续穿透期间每帧触发，参数为当前帧的完整 MTV 向量。</summary>
    public event Action<Vector3> OnPenetrationStay;
    
    /// <summary>穿透完全消除后的第一帧触发，无参数。</summary>
    public event Action OnPenetrationEnd;

    private Collider col;
    
    /// <summary>上一帧的修正向量：用于 Gizmos 绘制，使调试可视化与运行时状态同步。</summary>
    private Vector3 lastCorrection;
    
    /// <summary>
    /// 穿透状态标记：区分"刚进入穿透"与"已在穿透中"，
    /// 驱动 Start/Stay 事件的正确分发。
    /// </summary>
    private bool resolvingCollision;

    #endregion

    private void Start()
    {
        col = GetComponent<Collider>();
        
        // 订阅自身事件以演示消费方式：穿透深度映射为相机震动强度
        OnPenetrationStart += correction =>
        {
            float penetrationDepth = correction.magnitude;
            Debug.Log($"Started penetration, MTV = {penetrationDepth:F3}");

            Tween.ShakeCamera(
                Camera.main,
                strengthFactor: penetrationDepth * 2f,
                duration: 0.3f,
                frequency: 10
            );
        };
        OnPenetrationEnd += () => { Debug.Log("Penetration resolved."); };
    }

    private void Update()
    {
        // 调用扩展方法获取当前帧所有穿透的累加 MTV
        bool colliding = col.GetPenetrationsInLayer(obstacleLayers, out Vector3 correction);
        
        // 沿 MTV 方向添加微量偏移，防止 correction 接近零向量时 normalized 产生 NaN
        // 0.001 单位远小于视觉感知阈值，但足以保证向量运算的数值稳定性
        correction += correction.normalized * 0.001f;
        
        // 记录当前帧修正量供 Gizmos 使用；未碰撞时归零避免绘制残留线条
        lastCorrection = colliding ? correction : Vector3.zero;

        if (colliding)
        {
            // 状态机转换：根据 resolvingCollision 标记分发 Start 或 Stay 事件
            if (!resolvingCollision) OnPenetrationStart?.Invoke(correction);
            else OnPenetrationStay?.Invoke(correction);

            resolvingCollision = true;

            if (autoResolve)
            {
                // 渐进修正：Lerp(zero, correction, 0.05) 每帧只移动剩余距离的 5%
                // 形成指数衰减曲线，避免大穿透量时的瞬移感
                // 即时修正：直接应用完整 MTV，适合需要严格防穿模的场景
                Vector3 delta = smoothResolve
                    ? Vector3.Lerp(Vector3.zero, correction, 0.05f)
                    : correction;
                transform.position += delta;
            }
            
            Debug.Log($"Colliding, MTV = {correction.magnitude:F3}");
        }
        else
        {
            // 从穿透态回到空闲态的第一帧触发 End 事件
            if (resolvingCollision) OnPenetrationEnd?.Invoke();
            resolvingCollision = false;
        }
    }
    
    /// <summary>
    /// 编辑器/运行时 Gizmos 绘制：将 MTV 向量可视化为从碰撞体中心出发的有向线段。
    /// 
    /// 💡 防御性 null 检查：
    ///   OnDrawGizmos 可能在 Start 之前被编辑器调用（如场景加载预览），
    ///   此时 col 尚未初始化，需延迟获取以避免 NullReferenceException。
    ///   
    /// 💡 绘制语义：
    ///   线段起点 = 碰撞体包围盒中心（MTV 的参考原点）
    ///   线段终点 = 中心 + lastCorrection（修正目标位置）
    ///   球体标记 = 终点位置，增强方向辨识度
    ///   仅当 lastCorrection 非零时绘制，避免空闲状态下满屏无效线条。
    /// </summary>
    private void OnDrawGizmos()
    {
        if (col == null) col = GetComponent<Collider>();
        if (col == null) return;

        if (lastCorrection != Vector3.zero)
        {
            Vector3 start = col.bounds.center;
            Vector3 end = start + lastCorrection;
            Gizmos.color = mtvColor;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.05f);
        }
    }
}