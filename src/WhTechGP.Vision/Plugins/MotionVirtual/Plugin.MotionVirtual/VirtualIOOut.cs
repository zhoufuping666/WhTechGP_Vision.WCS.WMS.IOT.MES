using System;
using VM.Start.Core;

namespace Plugin.MotionVirtual
{
    /// <summary>
    /// 虚拟输出点：设定值即回读状态，不写任何硬件。
    /// </summary>
    [Serializable]
    public class VirtualIOOut : IOOut
    {
        public VirtualIOOut()
        {
        }

        public override bool SetValue(bool setValue)
        {
            // 注意不要在这里再写 Value：基类 Value 的 setter 本身就会回调 SetValue，
            // 再写一次会无限递归（栈溢出而不是报错，很难查）。基类已经写过 _Value，
            // 这里只负责把回读状态同步过去，界面和流程读到的一致。
            State = setValue;
            return true;
        }
    }
}
