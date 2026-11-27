// AUTO-GENERATED from 原版 metadata - OpenCV-backed compatibility layer
// 已实现：原版 CvMouseEventArgs 兼容层（GDI+ 后端）
using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Windows.Forms;
using System.Drawing;

namespace OpenCvDotNet
{
    public class CvMouseEventArgs : System.EventArgs
    {
        // 保留自动生成的私有字段
        private System.Windows.Forms.MouseButtons button;
        private System.Int32 clicks;
        private System.Double x;
        private System.Double y;
        private System.Int32 delta;

        /// <summary>控件像素坐标（相对 CvWindowControl 左上角），与图像坐标 X/Y 同时提供。</summary>
        public System.Double ControlX { get; set; }

        /// <summary>控件像素坐标（相对 CvWindowControl 左上角）。</summary>
        public System.Double ControlY { get; set; }

        public CvMouseEventArgs()
        {
        }

        public CvMouseEventArgs(
            System.Windows.Forms.MouseButtons button,
            System.Int32 clicks,
            System.Double imageX,
            System.Double imageY,
            System.Int32 delta)
        {
            this.button = button;
            this.clicks = clicks;
            this.x = imageX;   // 图像列坐标（column）
            this.y = imageY;   // 图像行坐标（row）
            this.delta = delta;
            this.ControlX = imageX;
            this.ControlY = imageY;
        }

        public System.Windows.Forms.MouseButtons Button
        {
            get { return button; }
            set { button = value; }
        }

        public System.Int32 Clicks
        {
            get { return clicks; }
            set { clicks = value; }
        }

        /// <summary>鼠标 X（图像列坐标，按当前 SetPart 映射）。</summary>
        public System.Double X
        {
            get { return x; }
            set { x = value; }
        }

        /// <summary>鼠标 Y（图像行坐标，按当前 SetPart 映射）。</summary>
        public System.Double Y
        {
            get { return y; }
            set { y = value; }
        }

        /// <summary>滚轮增量，向上为正。</summary>
        public System.Int32 Delta
        {
            get { return delta; }
            set { delta = value; }
        }

        /// <summary>是否处于拖拽状态（左键或中键按下）。</summary>
        public System.Boolean IsDragging()
        {
            return (button & System.Windows.Forms.MouseButtons.Left) != 0
                || (button & System.Windows.Forms.MouseButtons.Middle) != 0;
        }
    }
}
