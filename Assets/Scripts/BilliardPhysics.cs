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
        _balls.AddRange(FindObjectsByType<BallMotion>(FindObjectsSortMode.None));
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

                // 两球的 pos
                Vector2 pa = a.Position;
                Vector2 pb = b.Position;
                Vector2 d = pb - pa;
                float dist = d.magnitude; // 两球的距离

                // 没撞上
                if (dist >= minDist) continue;

                // 撞上了
                // Vector2 n = d / dist; // 归一化
                Vector2 n = dist > 1e-6f ? d / dist : new Vector2(1f, 0f); // 重叠认为往x方向创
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

    // void Update()
    // {

    // }
}
