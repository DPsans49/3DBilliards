using System.Collections.Generic;
using UnityEngine;
// 球的碰撞(不带旋转)

// 执行顺序排在 BallMotion(默认 0) 之后：先各自积分，再统一解碰撞
[DefaultExecutionOrder(50)]
public class BilliardPhysics : MonoBehaviour
{
    public float ballRestitution = 0.95f; // 球碰撞损失系数
                                          // public float ballRestitution = 1.0f; // 球碰撞损失系数
                                          // public float ballRestitution = 0f; // 球碰撞损失系数

    // 碰撞事件
    public event System.Action<BallMotion, BallMotion> BallHit; // 两颗球撞上了

    readonly List<BallMotion> _balls = new List<BallMotion>(); // 所有球
    void Start()
    {
        // 所有 BallMotion
        _balls.AddRange(BallMotion.FindAll());
    }

    void FixedUpdate()
    {
        float minDist = TableLayout.BallRadius * 2f; // 两球球心最小距离
        for (int i = 0; i < _balls.Count; i++)
        {
            var a = _balls[i];
            if (a.isPotted) continue;
            // 遍历每个球的交互?
            for (int k = i + 1; k < _balls.Count; k++)
            {
                var b = _balls[k];
                if (b.isPotted) continue;

                // 撞上了
                Vector2 pa = a.Position;
                Vector2 pb = b.Position;
                Vector2 d = pb - pa;
                float dist = d.magnitude;

                // 没撞上
                if (dist >= minDist) continue;

                Vector2 centerN = dist > 1e-6f ? d / dist : new Vector2(1f, 0f);

                // 只有相互接近时才用扫掠法线; 已经在分开的球用球心连线分离,
                // 否则可能把刚撞开的两个球又往中间推
                float closing = Vector2.Dot(a.velocity - b.velocity, d);
                Vector2 n = closing > 0f
                    ? ContactNormal(a, b, centerN)
                    : centerN;

                // 位置修正 把重叠消掉
                float overlap = minDist - dist;
                a.Position = pa - n * (overlap * 0.5f);
                b.Position = pb + n * (overlap * 0.5f);

                float vn = Vector2.Dot(b.velocity - a.velocity, n);
                // 在相互远离
                if (vn >= 0f) continue;

                // 动量守恒 交换法向速度
                // vn 相当于 a b 速度差 在碰撞方向上的分量
                float impulse = -(1f + ballRestitution) * vn * 0.5f;
                a.velocity -= n * impulse;
                b.velocity += n * impulse;
                BallHit?.Invoke(a, b);
            }
        }
    }

    // 求两球真正的接触法线:
    // 以相对速度方向为直线, 和目标球半径 2R 的碰撞圆求交, 取进入碰撞圆的交点.
    // 这样即使一个物理步已经穿进去一点, 法线仍然是未穿透时的方向, 切球不会被带偏.
    static Vector2 ContactNormal(BallMotion a, BallMotion b, Vector2 fallback)
    {
        Vector2 rel = a.velocity - b.velocity;
        float speed = rel.magnitude;
        if (speed < 1e-6f) return fallback;

        Vector2 u = rel / speed;
        Vector2 f = a.Position - b.Position;

        float bb = Vector2.Dot(f, u);
        float cc = f.sqrMagnitude
                 - 4f * TableLayout.BallRadius * TableLayout.BallRadius;
        float disc = bb * bb - cc;
        if (disc < 0f) return fallback;

        float t = -bb - Mathf.Sqrt(disc); // 进入碰撞圆的那个根
        Vector2 contact = a.Position + u * t;

        Vector2 n = b.Position - contact;
        if (n.sqrMagnitude < 1e-10f) return fallback;
        return n.normalized;
    }

    // void Update()
    // {

    // }
}
