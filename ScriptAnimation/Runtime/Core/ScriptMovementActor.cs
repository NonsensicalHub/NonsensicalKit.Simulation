namespace NonsensicalKit.ScriptAnimation
{
    /// <summary>
    /// 移动轨绑定基类。路径车、叉车、潜伏车、CTU、穿梭车、堆垛机走这条继承链。
    /// Timeline 用它过滤拖入与轨道绑定，避免移动物体被绑到专用轨。
    /// </summary>
    public abstract class ScriptMovementActor : ScriptAnimActor
    {
    }
}
