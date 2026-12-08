using UnityEngine;

namespace D225.Core
{
    /// <summary>
    /// 把「站立锚点」贴到实际地面。
    ///
    /// 关卡的落点坐标是手填的（Spawn 的 y 一直是 -1.04），而地面碰撞体会单独调整
    /// （v0.5 把七个场景的地面顶面从 -1.84 下调到 -2.24）。两者一错位，玩家就会被放到
    /// 离地 1.2 米的位置，然后自由落体约 0.5 秒 —— 看起来像「切场景后从天上掉下来」。
    ///
    /// 这里向下投射取实际地面，放在代码里而不是改数据，是因为数据还会被下一次重建覆盖。
    /// </summary>
    public static class GroundSnap
    {
        /// <summary>投射起点比锚点高多少。抬太高会先打到天花板，压低又可能漏掉地面。</summary>
        private const float ProbeLift = 0.1f;

        /// <summary>向下探测的最大距离，够覆盖两层楼高即可。</summary>
        private const float ProbeReach = 6f;

        /// <summary>
        /// 返回贴地后的坐标（x 不变）。
        /// 脚下什么都没有时原样返回，让落点配错的问题显形，而不是被悄悄拉到别处。
        /// </summary>
        /// <param name="anchor">关卡数据里的站立锚点。</param>
        /// <param name="playerRoot">玩家根节点：用于排除玩家自己的碰撞盒，并按它的碰撞盒底部对齐。</param>
        public static Vector2 Snap(Vector2 anchor, Transform playerRoot)
        {
            // 切场景/瞬移后 transform 可能还没同步进物理世界，先同步一次再投射
            Physics2D.SyncTransforms();

            var origin = new Vector2(anchor.x, anchor.y + ProbeLift);
            RaycastHit2D[] hits = Physics2D.RaycastAll(origin, Vector2.down, ProbeReach);

            float top = float.NegativeInfinity;
            for (int i = 0; i < hits.Length; i++)
            {
                Collider2D col = hits[i].collider;
                if (col == null || col.isTrigger)
                {
                    continue;
                }

                // 射线起点可能落在玩家自己的碰撞盒里（此时玩家还在场景预设位置），要排除自己
                if (playerRoot != null && col.transform.IsChildOf(playerRoot))
                {
                    continue;
                }

                // 取最高的那一面：脚下若是台阶或柜子顶，站上去比穿过去合理
                if (hits[i].point.y > top)
                {
                    top = hits[i].point.y;
                }
            }

            if (top == float.NegativeInfinity)
            {
                return anchor;
            }

            return new Vector2(anchor.x, top + FootGap(playerRoot));
        }

        /// <summary>
        /// 玩家根节点到碰撞盒底部的高度差。
        /// 当前玩家预制体 offset 0.85、半高 0.85、缩放 1.6，底部正好在根节点上，通常返回 0；
        /// 换成别的角色预制体（缩放/偏移变了）也不用改这里。
        /// </summary>
        private static float FootGap(Transform playerRoot)
        {
            if (playerRoot == null)
            {
                return 0f;
            }

            Collider2D col = playerRoot.GetComponent<Collider2D>();
            if (col == null)
            {
                col = playerRoot.GetComponentInChildren<Collider2D>();
            }

            if (col == null)
            {
                return 0f;
            }

            return Mathf.Max(0f, playerRoot.position.y - col.bounds.min.y);
        }
    }
}
