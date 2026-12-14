using UnityEngine;
// 球的运动

// 防止多次添加脚本
[DisallowMultipleComponent]
public class BallMotion : MonoBehaviour
{
    public Vector2 velocity; // 速度 矢量
    public float frictionDecel = 0.4f; // 减速加速度
    // public float frictionDecel = 0.5f; // 减速加速度
    // public float frictionDecel = 0f; // 减速加速度
    public float restitution = 0.9f; // 库边恢复系数 触库边反弹

    public int number; // 球号，0 = 白球

    // 库碰撞事件
    public event System.Action<BallMotion> RailHit; // 撞到库边

    public Vector2 Position // 位置
    {
        get => new Vector2(transform.position.x, transform.position.z);
        set => transform.position = new Vector3(value.x, transform.position.y, value.y);
    }

    // 旋转相关
    public Vector3 angularVelocity; // 角速度 rad/s, 世界坐标系
    public float slipFriction = 0.2f; // 滑动摩擦系数
    public float wallFriction = 0.2f; // 库边摩擦系数
    public float spinDecay = 1.2f; // 竖直轴自旋衰减(/s)
    // public float spinDecay = 3f;

    // 落袋相关
    public bool isPotted; // 活着吗
    public event System.Action<BallMotion> Potted; // 落袋瞬间事件(用于花色判定


    void FixedUpdate()
    {
        if (isPotted) return; // 死了就不动了
        float dt = Time.fixedDeltaTime; // dt(

        // 算位置
        Vector2 p = Position;
        p += velocity * dt;

        // 球心只能到库边缩一圈 (碰撞箱?)
        float R = TableLayout.BallRadius;
        float maxX = TableLayout.PlayLength * 0.5f - R;
        float maxZ = TableLayout.PlayWidth * 0.5f - R;

        // 库边损失
        if (p.x > maxX)
        {
            p.x = maxX;
            HitWall(new Vector2(-1f, 0f));
        }
        else if (p.x < -maxX)
        {
            p.x = -maxX;
            HitWall(new Vector2(1f, 0f));
        }

        if (p.y > maxZ)
        {
            p.y = maxZ;
            HitWall(new Vector2(0f, -1f));
        }
        else if (p.y < -maxZ)
        {
            p.y = -maxZ;
            HitWall(new Vector2(0f, 1f));
        }

        Position = p;
        // 袋口检察
        if (CheckPocket(p)) return;

        // 恒定减速
        // float speed = velocity.magnitude; // 速率
        // if (speed <= 0f) return;

        // float slowed = speed - frictionDecel * dt;
        // velocity = slowed > 0f ? velocity * (slowed / speed) : Vector2.zero;

        // 加塞减速
        float g = 9.81f;

        // 接触点的滑动速度
        Vector2 slip = new Vector2(
            velocity.x + R * angularVelocity.z,
            velocity.y - R * angularVelocity.x);

        float slipSpeed = slip.magnitude;
        float dv = slipFriction * g * dt;

        if (slipSpeed > 3.5f * dv)
        {
            // 打滑 摩擦同时改速度 和 角速度
            Vector2 u = slip / slipSpeed;

            velocity -= u * dv;
            angularVelocity.x += 2.5f * slipFriction * g / R * u.y * dt;
            angularVelocity.z -= 2.5f * slipFriction * g / R * u.x * dt;
        }
        else
        {
            // 打滑结束
            if (slipSpeed > 1e-6f)
                velocity -= slip / slipSpeed * (slipSpeed / 3.5f);

            // 纯滚动 角速度由速度锁定 只剩滚动阻力
            angularVelocity.x = velocity.y / R;
            angularVelocity.z = -velocity.x / R;

            float speed = velocity.magnitude;
            if (speed > 0f)
            {
                float slowed = speed - frictionDecel * dt;
                velocity = slowed > 0f ? velocity * (slowed / speed) : Vector2.zero;
            }
        }
        // 竖直轴衰减
        angularVelocity.y *= Mathf.Exp(-spinDecay * dt);
        if (Mathf.Abs(angularVelocity.y) < 0.05f) angularVelocity.y = 0f; // 截断

        // 让球体转起来 (等加条纹贴图
        transform.Rotate(angularVelocity * (dt * Mathf.Rad2Deg), Space.World);
    }

    // 创库 法向按恢复系数反弹，切向被旋转带着走
    void HitWall(Vector2 n)
    {
        float R = TableLayout.BallRadius;
        // 法向速度
        float vn = Vector2.Dot(velocity, n);
        if (vn >= 0f) return; // 已经在远离了

        float jn = -(1f + restitution) * vn; // 法向冲量
        velocity += n * jn;

        // 墙面切向
        Vector2 t = new Vector2(-n.y, n.x);

        // 接触点切向速度 = 球心切向速度 + 自旋带来的那一份
        float slip = Vector2.Dot(velocity, t) + R * angularVelocity.y;
        if (Mathf.Abs(slip) < 1e-6f) return; // 没有切向 (直创库边啊?)

        float jt = Mathf.Min(wallFriction * jn, Mathf.Abs(slip) / 3.5f);
        float Js = -Mathf.Sign(slip) * jt;

        velocity += t * Js;

        // 切向冲量产生的力矩, 改竖直轴自旋
        Vector3 r = new Vector3(-n.x, 0f, -n.y) * R;
        Vector3 J = new Vector3(t.x, 0f, t.y) * Js;
        angularVelocity += Vector3.Cross(r, J) / (0.4f * R * R);
        RailHit?.Invoke(this);
    }

    bool CheckPocket(Vector2 p)
    {
        float r2 = TableLayout.PocketRadius * TableLayout.PocketRadius; // 袋口半径平方
        // 所有袋口
        for (int i = 0; i < TableLayout.Pockets.Length; i++)
        {
            Vector3 pp = TableLayout.Pockets[i];
            // 中心点进入袋口
            if ((p - new Vector2(pp.x, pp.z)).sqrMagnitude < r2)
            {
                Pot();
                return true;
            }
        }
        return false;
    }

    // 入袋处理
    void Pot()
    {
        isPotted = true;
        velocity = Vector2.zero;
        GetComponent<Renderer>().enabled = false; // 不再渲染
        Potted?.Invoke(this);
    }

    // ---------------- 共用查询 ----------------

    // 所有球 (场景由 TableBuilder 运行时生成)
    public static BallMotion[] FindAll()
    {
        return FindObjectsByType<BallMotion>(FindObjectsSortMode.None);
    }

    // 找白球: 生成时命名为 Ball_00
    public static BallMotion FindCue(BallMotion[] balls)
    {
        if (balls == null) return null;

        foreach (var b in balls)
            if (b != null && b.name == "Ball_00") return b;

        return null;
    }

    // 有没有球在动; 所有控制器共用同一个阈值
    public static bool AnyMoving(BallMotion[] balls)
    {
        if (balls == null) return false;

        foreach (var b in balls)
        {
            if (b == null || b.isPotted) continue;
            if (b.velocity.sqrMagnitude > 1e-4f) return true;
        }

        return false;
    }

    // void Start()
    // {

    // }

    // void Update()
    // {

    // }
}
