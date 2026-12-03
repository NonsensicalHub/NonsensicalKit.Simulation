namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 专用轨绑定基类。机械臂、显隐、开箱、缠膜、世界旋转锁定等走这条继承链。
    /// Timeline 用它过滤拖入与轨道绑定，避免专用组件被绑到移动轨。
    /// </summary>
    public abstract class ScriptDedicatedActor : ScriptAnimActor
    {
    }
}
