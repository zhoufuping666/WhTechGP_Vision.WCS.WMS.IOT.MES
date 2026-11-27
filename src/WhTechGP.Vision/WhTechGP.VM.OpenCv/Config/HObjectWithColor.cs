using OpenCvDotNet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace VM.OpenCv.Config
{
    /// <summary>
    /// 显示xld和region 带有颜色
    /// </summary>
    class HObjectWithColor
    {
        public bool IsFill { get; set; }
        public string Color { get; set; }
        public CvObject CvObject { get; set; }
        /// <summary>
        /// CvObject
        /// </summary>
        /// <param name="_hbj">类型</param>
        /// <param name="_color">颜色</param>
        public HObjectWithColor(CvObject _hbj, string _color, bool isFill)
        {
            CvObject = _hbj;
            Color = _color;
            IsFill = isFill;
        }
    }
}
