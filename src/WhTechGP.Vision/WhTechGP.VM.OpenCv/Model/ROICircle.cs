using System;
using OpenCvDotNet;
using System.Xml.Serialization;

namespace VM.OpenCv.Model
{
    /// <summary>
    /// This class demonstrates one of the possible implementations for a 
    /// circular ROI. ROICircle inherits from the base class ROI and 
    /// implements (besides other auxiliary methods) all virtual methods 
    /// defined in ROI.cs.
    /// </summary>
    [Serializable]
    public class ROICircle : ROI
    {
        public bool Status;
        public string PointOrder = "positive";
        public double StartPhi, EndPhi;  // first handle
        public double _CenterX;
        /// <summary>圆心坐标X</summary>
        public double CenterX
        {
            get { return _CenterX; }
            set { Set(ref _CenterX, value); }
        }
        public double _CenterY;
        /// <summary>圆心坐标Y</summary>
        public double CenterY
        {
            get { return _CenterY; }
            set { Set(ref _CenterY, value); }
        }
        public double _Radius;
        /// <summary>半径</summary>
        public double Radius
        {
            get { return _Radius; }
            set { Set(ref _Radius, value); }
        }
        public ROICircle()
        {
            Type = ROIType.Circle;
            NumHandles = 2; // one at corner of circle + midpoint
            ActiveHandleId = 1;
            Status = true;
        }
        public string GetName()
        {
            return "";
        }
        public ROICircle(double row, double col, double Radius)
        {
            Type = ROIType.Circle;
            CreateCircle(row, col, Radius);
        }
        public override void CreateCircle(double row, double col, double Radius)
        {
            base.CreateCircle(row, col, Radius);
            CenterY = row;
            CenterX = col;

            this.Radius = Radius;

            StartPhi = CenterY;
            EndPhi = CenterX + Radius;
            Status = true;
        }
        /// <summary>Creates a new ROI instance at the mouse position</summary>
        public override void CreateROI(double midX, double midY)
        {
            CenterY = midY;
            CenterX = midX;

            Radius = 100;

            StartPhi = CenterY;
            EndPhi = CenterX + Radius;
        }
        /// <summary>Paints the ROI into the supplied window</summary>
        /// <param name="window">鍘熺増 window</param>
        public override void Draw(OpenCvDotNet.CvWindow window)
        {
            window.SetDraw("margin");
            window.DispCircle(CenterY, CenterX, Radius);
            window.SetDraw("fill");
            window.DispRectangle2(StartPhi, EndPhi, 0, 4, 4);
            window.DispRectangle2(CenterY, CenterX, 0, 4, 4);
        }
        /// <summary> 
        /// Returns the distance of the ROI handle being
        /// closest to the image point(x,y)
        /// </summary>
        public override double DistToClosestHandle(double x, double y)
        {
            double max = 10000;
            double[] val = new double[NumHandles];

            val[0] = CvMisc.DistancePp(y, x, StartPhi, EndPhi); // border handle 
            val[1] = CvMisc.DistancePp(y, x, CenterY, CenterX); // midpoint 

            for (int i = 0; i < NumHandles; i++)
            {
                if (val[i] < max)
                {
                    max = val[i];
                    ActiveHandleId = i;
                }
            }// end of for 
            return val[ActiveHandleId];
        }
        /// <summary> 
        /// Paints the active handle of the ROI object into the supplied window 
        /// </summary>
        public override void DisplayActive(OpenCvDotNet.CvWindow window)
        {

            switch (ActiveHandleId)
            {
                case 0:
                    window.DispRectangle2(StartPhi, EndPhi, 0, 4, 4);
                    break;
                case 1:
                    window.DispRectangle2(CenterY, CenterX, 0, 4, 4);
                    break;
            }
        }
        /// <summary>Gets the 鍘熺増 region described by the ROI</summary>
        public override CvRegion GetRegion()
        {
            CvRegion region = new CvRegion();
            region.GenCircle(CenterY, CenterX, Radius);
            return region;
        }
        public override CvXLDCont GetXLD()
        {
            CvXLDCont xld = new CvXLDCont();
            xld.GenCircleContourXld(CenterX, CenterY, Radius, StartPhi, EndPhi, PointOrder, 1.0);
            return xld;
        }
        public override double GetDistanceFromStartPoint(double row, double col)
        {
            double sRow = CenterY; // assumption: we have an angle starting at 0.0
            double sCol = CenterX + 1 * Radius;

            double angle = CvMisc.AngleLl(CenterY, CenterX, sRow, sCol, CenterY, CenterX, row, col);

            if (angle < 0)
                angle += 2 * Math.PI;

            return (Radius * angle);
        }
        /// <summary>
        /// Gets the model information described by 
        /// the  ROI
        /// </summary> 
        public override CvTuple GetModelData()
        {
            return new CvTuple(new double[] { CenterY, CenterX, Radius });
        }
        /// <summary> 
        /// Recalculates the shape of the ROI. Translation is 
        /// performed at the active handle of the ROI object 
        /// for the image coordinate (x,y)
        /// </summary>
        public override void moveByHandle(double newX, double newY)
        {
            CvTuple distance;
            double shiftX, shiftY;

            switch (ActiveHandleId)
            {
                case 0: // handle at circle border

                    StartPhi = newY;
                    EndPhi = newX;
                    CvOperatorSet.DistancePp(new CvTuple(StartPhi), new CvTuple(EndPhi),
                                            new CvTuple(CenterY), new CvTuple(CenterX),
                                            out distance);

                    Radius = distance[0].D;
                    break;
                case 1: // midpoint 

                    shiftY = CenterY - newY;
                    shiftX = CenterX - newX;

                    CenterY = newY;
                    CenterX = newX;

                    StartPhi -= shiftY;
                    EndPhi -= shiftX;
                    break;
            }
        }
        public object Clone()
        {
            return this.MemberwiseClone();
        }
    }//end of class
}//end of namespace
