using UnityEngine;

/// <summary>
/// Collider 扩展方法集：封装基于 Physics.ComputePenetration 的穿透检测与 MTV 计算。
/// 为自定义控制器提供零 GC 分配的碰撞解析基础设施。
/// </summary>
public static class ColliderExtensions
{
    /// <summary>
    /// 静态重叠检测缓存数组：
    /// OverlapBoxNonAlloc 将结果写入此数组而非内部分配新数组，
    /// 32 是经验上限，覆盖绝大多数单帧同时重叠的碰撞体数量。
    /// 静态生命周期确保整个游戏运行期间零堆分配。
    /// </summary>
    private static readonly Collider[] overlapCache = new Collider[32];
    
    /// <summary>
    /// 检测源碰撞体在指定层级中的所有穿透，并返回累加后的总修正向量。
    /// 
    /// 💡 MTV 累加的几何语义：
    ///   每个 ComputePenetration 返回的是"将 source 从 other 中分离出来的最短路径"。
    ///   多个穿透同时存在时，各 MTV 方向可能不同甚至部分抵消，
    ///   直接求和得到的是一个近似的全局分离方向——
    ///   它不是数学上严格的最优解，但在实时游戏中足够将物体推出所有重叠区域。
    ///   若需精确最优解应使用迭代投影或约束求解器，但单次累加已满足大多数防穿模需求。
    /// 
    /// 💡 自引用过滤 (other == source)：
    ///   OverlapBox 基于 AABB/包围盒粗筛，当 source 自身也在 layerMask 中时会被包含在结果里。
    ///   ComputePenetration 对同一碰撞体调用会返回无意义的零距离穿透，
    ///   显式跳过避免污染 totalCorrection。
    /// </summary>
    public static bool GetPenetrationsInLayer(this Collider source, LayerMask layerMask, out Vector3 totalCorrection)
    {
        totalCorrection = Vector3.zero;
        if (source == null) return false;
        
        // NonAlloc 版本：结果写入静态缓存，返回值仅为实际命中数量
        int count = Physics.OverlapBoxNonAlloc(
            source.bounds.center,
            source.bounds.extents,
            overlapCache,
            source.transform.rotation,
            layerMask
        );

        bool collided = false;

        for (int i = 0; i < count; i++)
        {
            Collider other = overlapCache[i];
            if (other == source) continue;
            
            // 精确穿透检测：仅当两个碰撞体确实重叠时才返回 true
            if (source.ComputePenetration(other, out Vector3 dire, out float dist))
            {
                collided = true;
                // 累加 MTV：direction * distance = 带长度的分离向量
                totalCorrection += dire * dist;
            }
        }

        return collided;
    }
    
    /// <summary>
    /// 计算两个碰撞体之间的最小翻译向量（MTV）。
    /// 
    /// 💡 对 Physics.ComputePenetration 的语义封装：
    ///   原生 API 要求分别传入 position/rotation，容易因手误传错参数导致静默错误。
    ///   此扩展方法直接从 Collider 组件读取当前变换状态，
    ///   将"计算 A 与 B 的穿透"表达为一个原子操作，消除参数错位风险。
    /// 
    /// 💡 direction 与 distance 的物理含义：
    ///   direction = 从 target 指向 source 的单位法线（分离方向）
    ///   distance  = 沿该方向需要移动 source 才能完全脱离 target 的最小距离
    ///   两者相乘即为完整的 MTV 向量，可直接叠加到 source.position 上完成分离。
    /// </summary>
    public static bool ComputePenetration(this Collider source, Collider target, out Vector3 direction,
        out float distance)
    {
        direction = Vector3.zero;
        distance = 0f;
        if (source == null || target == null) return false;

        return Physics.ComputePenetration(
            source, source.transform.position, source.transform.rotation,
            target, target.transform.position, target.transform.rotation,
            out direction, out distance
        );
    }
}