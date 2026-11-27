using OpenCvDotNet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace VM.OpenCv.Model
{
    /// <summary>
    /// This class demonstrates one of the possible implementations for a 
    /// linear ROI. ROICoordLine inherits from the base class ROI and 
    /// implements (besides other auxiliary methods) all virtual methods 
    /// defined in ROI.cs.
    /// </summary>
    [Serializable]
    public class ROICoordLine : ROI
    {
        public bool Status;
        /// <summary>起点行坐标</summary>
        public double StartY;
        /// <summary>起点列坐标</summary>
        public double StartX;
        /// <summary>终点行坐标</summary>
        public double EndY;
        /// <summary>终点列坐标</summary>
        public double EndX;
        /// <summary>中点行坐标</summary>
        public double MidX;
        /// <summary>中点列坐标</summary>
        public double MidY;
        /// <summary>直线角度</summary>
        public double Phi;
        /// <summary>直线长度</summary>
        public double Dist;
        /// <summary>行向量</summary>
        public double Nx;
        /// <summary>列向量</summary>
        public double Ny;
        /// <summary>X点集合</summary>
        public double[] X;
        /// <summary>Y点集合</summary>
        public double[] Y;
        /// <summary>直线上添加箭头显示</summary>
        private CvObject arrowHandleXLD;
        public ROICoordLine()
        {
            NumHandles = 3;        // two end points of line
            ActiveHandleId = 2;
            Status = true;
        }

        public ROICoordLine(double beginRow, double beginCol, double endRow, double endCol)
        {
            CreateCoordLine(beginRow, beginCol, endRow, endCol);
        }

        public override void CreateCoordLine(double beginRow, double beginCol, double endRow, double endCol)
        {
            base.CreateCoordLine(beginRow, beginCol, endRow, endCol);

            StartY = beginRow;
            StartX = beginCol;
            EndY = endRow;
            EndX = endCol;
            Ny = StartY - EndY;
            Nx = EndX - StartX;
            MidX = (StartY + EndY) / 2.0;
            MidY = (StartX + EndX) / 2.0;
            Phi = CvMisc.AngleLx(StartX, StartY, EndX, EndY);
            ShowArrowHandle();
            Status = true;
        }

        /// <summary>Creates a new ROI instance at the mouse position.</summary>
        public override void CreateROI(double midX, double midY)
        {
            MidX = midY;
            MidY = midX;

            StartY = MidX;
            StartX = MidY/* - 50*/;
            EndY = MidX;
            EndX = MidY/* + 50*/;

            Ny = StartY - EndY;
            Nx = EndX - StartX;

            ShowArrowHandle();
        }
        /// <summary>Paints the ROI into the supplied window.</summary>
        public override void Draw(CvWindow window)
        {
            window.SetDraw("margin");
            window.DispLine(StartY, StartX, EndY, EndX);
            window.SetDraw("fill");
            window.DispRectangle2(StartY, StartX, 0, 1, 1);
            window.DispObj(arrowHandleXLD);  //window.DispRectangle2( EndY, EndX, 0, 25, 25);
            window.DispRectangle2(MidX, MidY, 0, 1, 1);
            Phi = CvMisc.AngleLx(EndX, EndY, StartX, StartY);

            double rrow1 = 0;
            double ccol1 = CvMisc.DistancePp(StartY, StartX, EndY, EndX);
            double rrow2 = 0;
            double ccol2 = 0;

            CvHomMat2D T_Mid = new CvHomMat2D();
            double angle = CvMisc.AngleLx(StartY, StartX, EndY, EndX);
            T_Mid.HomMat2dIdentity();
            T_Mid = T_Mid.HomMat2dTranslate(StartY, StartX);
            T_Mid = T_Mid.HomMat2dRotate(angle - (Math.PI / 2), StartY, StartX);
            rrow1 = T_Mid.AffineTransPoint2d(rrow1, ccol1, out ccol1);
            rrow2 = T_Mid.AffineTransPoint2d(rrow2, ccol2, out ccol2);
            window.DispArrow(rrow2, ccol2, rrow1, ccol1, 1);
            SetFont(window, 10, "mono", "false", "false");
            SetMsg(window, "X", "image", EndX, EndY, "cyan", "false");
            SetMsg(window, "Y", "image", ccol1 + 5, rrow1 - 5, "cyan", "false");
        }

        /// <summary> 
        /// Returns the distance of the ROI handle being
        /// closest to the image point(x,y).
        /// </summary>
        public override double DistToClosestHandle(double x, double y)
        {

            double max = 10000;
            double[] val = new double[NumHandles];

            val[0] = CvMisc.DistancePp(y, x, StartY, StartX); // upper left 
            val[0] = CvMisc.DistancePp(y, x, EndY, EndX); // upper right 
            val[1] = CvMisc.DistancePp(y, x, MidX, MidY); // midpoint 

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
        /// Paints the active handle of the ROI object into the supplied window. 
        /// </summary>
        public override void DisplayActive(CvWindow window)
        {

            switch (ActiveHandleId)
            {
                case 0:
                    window.DispRectangle2(StartY, StartX, 0, 1, 1);
                    break;
                case 1:
                    window.DispObj(arrowHandleXLD); //window.DispRectangle2(EndY, EndX, 0, 25, 25);
                    break;
                case 2:
                    window.DispRectangle2(MidX, MidY, 0, 1, 1);
                    break;
            }
        }

        /// <summary>Gets the 原版 region described by the ROI.</summary>
        public override CvRegion GetRegion()
        {
            CvRegion region = new CvRegion();
            region.GenRegionLine(StartY, StartX, EndY, EndX);
            return region;
        }
        public override CvXLDCont GetXLD()
        {
            CvXLDCont xld = null;
            try
            {
                CvOperatorSet.GenContourPolygonXld(out CvObject m_ResultXLD, new CvTuple(StartX, EndX), new CvTuple(StartY, EndY));
                xld = new CvXLDCont(m_ResultXLD);
                return xld;
            }
            catch { }
            return xld;
        }
        public override double GetDistanceFromStartPoint(double row, double col)
        {
            double distance = CvMisc.DistancePp(row, col, StartY, StartX);
            return distance;
        }
        /// <summary>
        /// Gets the model information described by 
        /// the ROI.
        /// </summary> 
        public override CvTuple GetModelData()
        {
            return new CvTuple(new double[] { StartY, StartX, EndY, EndX });
        }

        /// <summary> 
        /// Recalculates the shape of the ROI. Translation is 
        /// performed at the active handle of the ROI object 
        /// for the image coordinate (x,y).
        /// </summary>
        public override void moveByHandle(double newX, double newY)
        {
            double lenR, lenC;

            switch (ActiveHandleId)
            {
                case 0: // first end point
                    StartY = newY;
                    StartX = newX;

                    MidX = (StartY + EndY) / 2;
                    MidY = (StartX + EndX) / 2;
                    break;
                case 1: // last end point
                    EndY = newY;
                    EndX = newX;

                    MidX = (StartY + EndY) / 2;
                    MidY = (StartX + EndX) / 2;
                    break;
                case 2: // midpoint 
                    lenR = StartY - MidX;
                    lenC = StartX - MidY;

                    MidX = newY;
                    MidY = newX;

                    StartY = MidX + lenR;
                    StartX = MidY + lenC;
                    EndY = MidX - lenR;
                    EndX = MidY - lenC;
                    break;
            }
            ShowArrowHandle();
        }

        /// <summary>
        /// Auxiliary method
        /// </summary>
        private void ShowArrowHandle()
        {
            double length, dr, dc, halfHW;
            double rrow1, ccol1, rowP1, colP1, rowP2, colP2;
            double headLength = 5;
            double headWidth = 5;
            arrowHandleXLD = new CvXLDCont();
            arrowHandleXLD.GenEmptyObj();

            arrowHandleXLD.Dispose();
            arrowHandleXLD.GenEmptyObj();
            rrow1 = StartY + (EndY - StartY) * 0.9;
            ccol1 = StartX + (EndX - StartX) * 0.9;

            length = CvMisc.DistancePp(rrow1, ccol1, EndY, EndX);
            if (length == 0)
                length = -1;

            dr = (EndY - rrow1) / length;
            dc = (EndX - ccol1) / length;

            halfHW = headWidth / 5;
            rowP1 = (rrow1 + (length - headLength) * dr + halfHW * dc);
            colP1 = (ccol1 + (length - headLength) * dc - halfHW * dr);
            rowP2 = (rrow1 + (length - headLength) * dr - halfHW * dc);
            colP2 = (ccol1 + (length - headLength) * dc + halfHW * dr);
            Phi = CvMisc.AngleLx(StartY, StartX, EndY, EndX);


            if (length == -1)
                CvOperatorSet.GenContourPolygonXld(out arrowHandleXLD, rrow1, ccol1);
            else
                CvOperatorSet.GenContourPolygonXld(out arrowHandleXLD, new CvTuple(new double[] { rrow1, EndY, rowP1, EndY, rowP2, EndY }), new CvTuple(new double[] { ccol1, EndX, colP1, EndX, colP2, EndX }));
        }
        public object Clone()
        {
            return this.MemberwiseClone();
        }
        public static void GenArrow(out CvObject ho_Arrow, CvTuple hv_Row1, CvTuple hv_Column1, CvTuple hv_Row2, CvTuple hv_Column2, CvTuple hv_HeadLength, CvTuple hv_HeadWidth)
        {
            CvTuple hv_Length = null, hv_ZeroLengthIndices = null;
            CvTuple hv_DR = null, hv_DC = null, hv_HalfHeadWidth = null;
            CvTuple hv_RowP1 = null, hv_ColP1 = null, hv_RowP2 = null;
            CvTuple hv_ColP2 = null, hv_Index = null;
            // Initialize local and output iconic Vars 
            ho_Arrow = new CvXLDCont();
            CvXLDCont ho_TempArrow = new CvXLDCont();
            CvOperatorSet.DistancePp(hv_Row1, hv_Column1, hv_Row2, hv_Column2, out hv_Length);
            //
            //Mark arrows with identical start and end point
            //(set Length to -1 to avoid division-by-zero exception)
            hv_ZeroLengthIndices = hv_Length.TupleFind(0);
            if ((int)(new CvTuple(hv_ZeroLengthIndices.TupleNotEqual(-1))) != 0)
            {
                if (hv_Length == null)
                    hv_Length = new CvTuple();
                hv_Length[hv_ZeroLengthIndices] = -1;
            }
            //
            //Calculate auxiliary Vars.
            hv_DR = (1.0 * (hv_Row2 - hv_Row1)) / hv_Length;
            hv_DC = (1.0 * (hv_Column2 - hv_Column1)) / hv_Length;
            hv_HalfHeadWidth = hv_HeadWidth / 2.0;
            //
            //Calculate end points of the arrow head.
            hv_RowP1 = (hv_Row1 + ((hv_Length - hv_HeadLength) * hv_DR)) + (hv_HalfHeadWidth * hv_DC);
            hv_ColP1 = (hv_Column1 + ((hv_Length - hv_HeadLength) * hv_DC)) - (hv_HalfHeadWidth * hv_DR);
            hv_RowP2 = (hv_Row1 + ((hv_Length - hv_HeadLength) * hv_DR)) - (hv_HalfHeadWidth * hv_DC);
            hv_ColP2 = (hv_Column1 + ((hv_Length - hv_HeadLength) * hv_DC)) + (hv_HalfHeadWidth * hv_DR);
            //
            //Finally create output XLD contour for each input point pair
            for (hv_Index = 0; (int)hv_Index <= (int)((new CvTuple(hv_Length.TupleLength())) - 1); hv_Index = (int)hv_Index + 1)
            {
                if ((int)(new CvTuple(((hv_Length.TupleSelect(hv_Index))).TupleEqual(-1))) != 0)
                {
                    //Create_ single points for arrows with identical start and end point
                    ho_TempArrow.Dispose();
                    ho_TempArrow.GenContourPolygonXld(hv_Row1.TupleSelect(hv_Index),
                        hv_Column1.TupleSelect(hv_Index));
                }
                else
                {
                    //Create arrow contour
                    ho_TempArrow.Dispose();
                    ho_TempArrow.GenContourPolygonXld(((((((((((hv_Row1.TupleSelect(
                        hv_Index))).TupleConcat(hv_Row2.TupleSelect(hv_Index)))).TupleConcat(
                        hv_RowP1.TupleSelect(hv_Index)))).TupleConcat(hv_Row2.TupleSelect(hv_Index)))).TupleConcat(
                        hv_RowP2.TupleSelect(hv_Index)))).TupleConcat(hv_Row2.TupleSelect(hv_Index)),
                        ((((((((((hv_Column1.TupleSelect(hv_Index))).TupleConcat(hv_Column2.TupleSelect(
                        hv_Index)))).TupleConcat(hv_ColP1.TupleSelect(hv_Index)))).TupleConcat(
                        hv_Column2.TupleSelect(hv_Index)))).TupleConcat(hv_ColP2.TupleSelect(
                        hv_Index)))).TupleConcat(hv_Column2.TupleSelect(hv_Index)));
                }
                if (!ho_Arrow.IsInitialized())
                {
                    ho_Arrow = ho_TempArrow;
                }
                ho_Arrow = ho_Arrow.ConcatObj(ho_TempArrow);
            }
            ho_TempArrow.Dispose();
            return;
        }


        /// <summary>
        /// 字体显示-窗口,内容,"",X,Y,颜色,背景
        /// </summary>
        /// <param name="hv_WindowHandle">窗口</param>
        /// <param name="hv_String">内容</param>
        /// <param name="hv_CoordSystem"></param>
        /// <param name="hv_Row">X</param>
        /// <param name="hv_Col">Y</param>
        /// <param name="hv_Color">颜色</param>
        /// <param name="hv_Box">背景</param>
        public static void SetMsg(CvTuple hv_WindowHandle, CvTuple hv_String, CvTuple hv_CoordSystem, CvTuple hv_Row, CvTuple hv_Col, CvTuple hv_Color, CvTuple hv_Box)
        {
            // Local iconic variables 
            // Local control variables 
            CvTuple hv_Red = null, hv_Green = null, hv_Blue = null;
            CvTuple hv_Row1Part = null, hv_Column1Part = null, hv_Row2Part = null;
            CvTuple hv_Column2Part = null, hv_RowWin = null, hv_ColumnWin = null;
            CvTuple hv_WidthWin = null, hv_HeightWin = null, hv_MaxAscent = null;
            CvTuple hv_MaxDescent = null, hv_MaxWidth = null, hv_MaxHeight = null;
            CvTuple hv_R1 = new CvTuple(), hv_C1 = new CvTuple(), hv_FactorRow = new CvTuple();
            CvTuple hv_FactorColumn = new CvTuple(), hv_UseShadow = null;
            CvTuple hv_ShadowColor = null, hv_Exception = new CvTuple();
            CvTuple hv_Width = new CvTuple(), hv_Index = new CvTuple();
            CvTuple hv_Ascent = new CvTuple(), hv_Descent = new CvTuple();
            CvTuple hv_W = new CvTuple(), hv_H = new CvTuple(), hv_FrameHeight = new CvTuple();
            CvTuple hv_FrameWidth = new CvTuple(), hv_R2 = new CvTuple();
            CvTuple hv_C2 = new CvTuple(), hv_DrawMode = new CvTuple();
            CvTuple hv_CurrentColor = new CvTuple();
            CvTuple hv_Box_COPY_INP_TMP = hv_Box.Clone();
            CvTuple hv_Color_COPY_INP_TMP = hv_Color.Clone();
            CvTuple hv_Column_COPY_INP_TMP = hv_Row.Clone();
            CvTuple hv_Row_COPY_INP_TMP = hv_Col.Clone();
            CvTuple hv_String_COPY_INP_TMP = hv_String.Clone();

            // Initialize local and output iconic variables 
            //This procedure displays text in a graphics window.
            //
            //Input parameters:
            //WindowHandle: The WindowHandle of the graphics window, where
            //   the message should be displayed
            //String: A tuple of strings containing the text message to be displayed
            //CoordSystem: If set to 'window', the text position is given
            //   with respect to the window coordinate system.
            //   If set to 'image', image coordinates are used.
            //   (This may be useful in zoomed images.)
            //Row: The row coordinate of the desired text position
            //   If set to -1, a default value of 12 is used.
            //Column: The column coordinate of the desired text position
            //   If set to -1, a default value of 12 is used.
            //Color: defines the color of the text as string.
            //   If set to [], '' or 'auto' the currently set color is used.
            //   If a tuple of strings is passed, the colors are used cyclically
            //   for each new textline.
            //Box: If Box[0] is set to 'true', the text is written within an orange box.
            //     If set to' false', no box is displayed.
            //     If set to a color string (e.g. 'white', '#FF00CC', etc.),
            //       the text is written in a box of that color.
            //     An optional second value for Box (Box[1]) controls if a shadow is displayed:
            //       'true' -> display a shadow in a default color
            //       'false' -> display no shadow (same as if no second value is given)
            //       otherwise -> use given string as color string for the shadow color
            //
            //Prepare window
            CvOperatorSet.GetRgb(hv_WindowHandle, out hv_Red, out hv_Green, out hv_Blue);
            CvOperatorSet.GetPart(hv_WindowHandle, out hv_Row1Part, out hv_Column1Part, out hv_Row2Part,
                out hv_Column2Part);
            CvOperatorSet.GetWindowExtents(hv_WindowHandle, out hv_RowWin, out hv_ColumnWin,
                out hv_WidthWin, out hv_HeightWin);
            CvOperatorSet.SetPart(hv_WindowHandle, 0, 0, hv_HeightWin - 1, hv_WidthWin - 1);
            //
            //default settings
            if ((int)(new CvTuple(hv_Row_COPY_INP_TMP.TupleEqual(-1))) != 0)
            {
                hv_Row_COPY_INP_TMP = 12;
            }
            if ((int)(new CvTuple(hv_Column_COPY_INP_TMP.TupleEqual(-1))) != 0)
            {
                hv_Column_COPY_INP_TMP = 12;
            }
            if ((int)(new CvTuple(hv_Color_COPY_INP_TMP.TupleEqual(new CvTuple()))) != 0)
            {
                hv_Color_COPY_INP_TMP = "";
            }
            //
            hv_String_COPY_INP_TMP = ((("" + hv_String_COPY_INP_TMP) + "")).TupleSplit("\n");
            //
            //Estimate extentions of text depending on font size.
            CvOperatorSet.GetFontExtents(hv_WindowHandle, out hv_MaxAscent, out hv_MaxDescent,
                out hv_MaxWidth, out hv_MaxHeight);
            if ((int)(new CvTuple(hv_CoordSystem.TupleEqual("window"))) != 0)
            {
                hv_R1 = hv_Row_COPY_INP_TMP.Clone();
                hv_C1 = hv_Column_COPY_INP_TMP.Clone();
            }
            else
            {
                //Transform image to window coordinates
                hv_FactorRow = (1.0 * hv_HeightWin) / ((hv_Row2Part - hv_Row1Part) + 1);
                hv_FactorColumn = (1.0 * hv_WidthWin) / ((hv_Column2Part - hv_Column1Part) + 1);
                hv_R1 = ((hv_Row_COPY_INP_TMP - hv_Row1Part) + 0.5) * hv_FactorRow;
                hv_C1 = ((hv_Column_COPY_INP_TMP - hv_Column1Part) + 0.5) * hv_FactorColumn;
            }
            //
            //Display text box depending on text size
            hv_UseShadow = 1;
            hv_ShadowColor = "gray";
            if ((int)(new CvTuple(((hv_Box_COPY_INP_TMP.TupleSelect(0))).TupleEqual("true"))) != 0)
            {
                if (hv_Box_COPY_INP_TMP == null)
                    hv_Box_COPY_INP_TMP = new CvTuple();
                hv_Box_COPY_INP_TMP[0] = "#fce9d4";
                hv_ShadowColor = "#f28d26";
            }
            if ((int)(new CvTuple((new CvTuple(hv_Box_COPY_INP_TMP.TupleLength())).TupleGreater(
                1))) != 0)
            {
                if ((int)(new CvTuple(((hv_Box_COPY_INP_TMP.TupleSelect(1))).TupleEqual("true"))) != 0)
                {
                    //Use default ShadowColor set above
                }
                else if ((int)(new CvTuple(((hv_Box_COPY_INP_TMP.TupleSelect(1))).TupleEqual(
                    "false"))) != 0)
                {
                    hv_UseShadow = 0;
                }
                else
                {
                    hv_ShadowColor = hv_Box_COPY_INP_TMP[1];
                    //Valid color?
                    try
                    {
                        CvOperatorSet.SetColor(hv_WindowHandle, hv_Box_COPY_INP_TMP.TupleSelect(
                            1));
                    }
                    // catch (Exception) 
                    catch (OpenCvException HDevExpDefaultException1)
                    {
                        HDevExpDefaultException1.ToCvTuple(out hv_Exception);
                        hv_Exception = "Wrong value of control parameter Box[1] (must be a 'true', 'false', or a valid color string)";
                        throw new OpenCvException(hv_Exception);
                    }
                }
            }
            if ((int)(new CvTuple(((hv_Box_COPY_INP_TMP.TupleSelect(0))).TupleNotEqual("false"))) != 0)
            {
                //Valid color?
                try
                {
                    CvOperatorSet.SetColor(hv_WindowHandle, hv_Box_COPY_INP_TMP.TupleSelect(0));
                }
                // catch (Exception) 
                catch (OpenCvException HDevExpDefaultException1)
                {
                    HDevExpDefaultException1.ToCvTuple(out hv_Exception);
                    hv_Exception = "Wrong value of control parameter Box[0] (must be a 'true', 'false', or a valid color string)";
                    throw new OpenCvException(hv_Exception);
                }
                //Calculate box extents
                hv_String_COPY_INP_TMP = (" " + hv_String_COPY_INP_TMP) + " ";
                hv_Width = new CvTuple();
                for (hv_Index = 0; (int)hv_Index <= (int)((new CvTuple(hv_String_COPY_INP_TMP.TupleLength()
                    )) - 1); hv_Index = (int)hv_Index + 1)
                {
                    CvOperatorSet.GetStringExtents(hv_WindowHandle, hv_String_COPY_INP_TMP.TupleSelect(
                        hv_Index), out hv_Ascent, out hv_Descent, out hv_W, out hv_H);
                    hv_Width = hv_Width.TupleConcat(hv_W);
                }
                hv_FrameHeight = hv_MaxHeight * (new CvTuple(hv_String_COPY_INP_TMP.TupleLength()
                    ));
                hv_FrameWidth = (((new CvTuple(0)).TupleConcat(hv_Width))).TupleMax();
                hv_R2 = hv_R1 + hv_FrameHeight;
                hv_C2 = hv_C1 + hv_FrameWidth;
                //Display rectangles
                CvOperatorSet.GetDraw(hv_WindowHandle, out hv_DrawMode);
                CvOperatorSet.SetDraw(hv_WindowHandle, "fill");
                //Set shadow color
                CvOperatorSet.SetColor(hv_WindowHandle, hv_ShadowColor);
                if ((int)(hv_UseShadow) != 0)
                {
                    CvOperatorSet.DispRectangle1(hv_WindowHandle, hv_R1 + 1, hv_C1 + 1, hv_R2 + 1, hv_C2 + 1);
                }
                //Set box color
                CvOperatorSet.SetColor(hv_WindowHandle, hv_Box_COPY_INP_TMP.TupleSelect(0));
                CvOperatorSet.DispRectangle1(hv_WindowHandle, hv_R1, hv_C1, hv_R2, hv_C2);
                CvOperatorSet.SetDraw(hv_WindowHandle, hv_DrawMode);
            }
            //Write text.
            for (hv_Index = 0; (int)hv_Index <= (int)((new CvTuple(hv_String_COPY_INP_TMP.TupleLength()
                )) - 1); hv_Index = (int)hv_Index + 1)
            {
                hv_CurrentColor = hv_Color_COPY_INP_TMP.TupleSelect(hv_Index % (new CvTuple(hv_Color_COPY_INP_TMP.TupleLength()
                    )));
                if ((int)((new CvTuple(hv_CurrentColor.TupleNotEqual(""))).TupleAnd(new CvTuple(hv_CurrentColor.TupleNotEqual(
                    "auto")))) != 0)
                {
                    CvOperatorSet.SetColor(hv_WindowHandle, hv_CurrentColor);
                }
                else
                {
                    CvOperatorSet.SetRgb(hv_WindowHandle, hv_Red, hv_Green, hv_Blue);
                }
                hv_Row_COPY_INP_TMP = hv_R1 + (hv_MaxHeight * hv_Index);
                CvOperatorSet.SetTposition(hv_WindowHandle, hv_Row_COPY_INP_TMP, hv_C1);
                CvOperatorSet.WriteString(hv_WindowHandle, hv_String_COPY_INP_TMP.TupleSelect(
                    hv_Index));
            }
            //Reset changed window settings
            CvOperatorSet.SetRgb(hv_WindowHandle, hv_Red, hv_Green, hv_Blue);
            CvOperatorSet.SetPart(hv_WindowHandle, hv_Row1Part, hv_Column1Part, hv_Row2Part,
                hv_Column2Part);

            return;
        }
        /// <summary>
        /// 设置字体-窗,大小,字体,粗体,倾斜
        /// </summary>
        /// <param name="hv_WindowHandle">窗体句柄</param>
        /// <param name="hv_Size">大小</param>
        /// <param name="hv_Font">字体</param>
        /// <param name="hv_Bold">粗体</param>
        /// <param name="hv_Slant">倾斜</param>
        public static void SetFont(CvTuple hv_WindowHandle, CvTuple hv_Size, CvTuple hv_Font, CvTuple hv_Bold, CvTuple hv_Slant)
        {
            // Local iconic variables 
            // Local control variables 
            CvTuple hv_OS = null, hv_BufferWindowHandle = new CvTuple();
            CvTuple hv_Ascent = new CvTuple(), hv_Descent = new CvTuple();
            CvTuple hv_Width = new CvTuple(), hv_Height = new CvTuple();
            CvTuple hv_Scale = new CvTuple(), hv_Exception = new CvTuple();
            CvTuple hv_SubFamily = new CvTuple(), hv_Fonts = new CvTuple();
            CvTuple hv_SystemFonts = new CvTuple(), hv_Guess = new CvTuple();
            CvTuple hv_I = new CvTuple(), hv_Index = new CvTuple(), hv_AllowedFontSizes = new CvTuple();
            CvTuple hv_Distances = new CvTuple(), hv_Indices = new CvTuple();
            CvTuple hv_FontSelRegexp = new CvTuple(), hv_FontsCourier = new CvTuple();
            CvTuple hv_Bold_COPY_INP_TMP = hv_Bold.Clone();
            CvTuple hv_Font_COPY_INP_TMP = hv_Font.Clone();
            CvTuple hv_Size_COPY_INP_TMP = hv_Size.Clone();
            CvTuple hv_Slant_COPY_INP_TMP = hv_Slant.Clone();

            // Initialize local and output iconic variables 
            //This procedure sets the text font of the current window with
            //the specified attributes.
            //It is assumed that following fonts are installed on the system:
            //Windows: Courier New, Arial Times New Roman
            //Mac OS X: CourierNewPS, Arial, TimesNewRomanPS
            //Linux: courier, helvetica, times
            //Because fonts are displayed smaller on Linux than on Windows,
            //a scaling factor of 1.25 is used the get comparable results.
            //For Linux, only a limited number of font sizes is supported,
            //to get comparable results, it is recommended to use one of the
            //following sizes: 9, 11, 14, 16, 20, 27
            //(which will be mapped internally on Linux systems to 11, 14, 17, 20, 25, 34)
            //
            //Input parameters:
            //WindowHandle: The graphics window for which the font will be set
            //Size: The font size. If Size=-1, the default of 16 is used.
            //Bold: If set to 'true', a bold font is used
            //Slant: If set to 'true', a slanted font is used
            //
            CvOperatorSet.GetSystem("operating_system", out hv_OS);
            // dev_get_preferences(...); only in hdevelop
            // dev_set_preferences(...); only in hdevelop
            if ((int)((new CvTuple(hv_Size_COPY_INP_TMP.TupleEqual(new CvTuple()))).TupleOr(
                new CvTuple(hv_Size_COPY_INP_TMP.TupleEqual(-1)))) != 0)
            {
                hv_Size_COPY_INP_TMP = 16;
            }
            if ((int)(new CvTuple(((hv_OS.TupleSubstr(0, 2))).TupleEqual("Win"))) != 0)
            {
                //Set font on Windows systems
                try
                {
                    //Check, if font scaling is switched on
                    CvOperatorSet.OpenWindow(0, 0, 256, 256, 0, "buffer", "", out hv_BufferWindowHandle);
                    CvOperatorSet.SetFont(hv_BufferWindowHandle, "-Consolas-16-*-0-*-*-1-");
                    CvOperatorSet.GetStringExtents(hv_BufferWindowHandle, "test_string", out hv_Ascent,
                        out hv_Descent, out hv_Width, out hv_Height);
                    //Expected width is 110
                    hv_Scale = 110.0 / hv_Width;
                    hv_Size_COPY_INP_TMP = ((hv_Size_COPY_INP_TMP * hv_Scale)).TupleInt();
                    CvOperatorSet.CloseWindow(hv_BufferWindowHandle);
                }
                // catch (Exception) 
                catch (OpenCvException HDevExpDefaultException1)
                {
                    HDevExpDefaultException1.ToCvTuple(out hv_Exception);
                    //throw (Exception)
                }
                if ((int)((new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("Courier"))).TupleOr(
                    new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("courier")))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "Courier New";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("mono"))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "Consolas";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("sans"))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "Arial";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("serif"))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "Times New Roman";
                }
                if ((int)(new CvTuple(hv_Bold_COPY_INP_TMP.TupleEqual("true"))) != 0)
                {
                    hv_Bold_COPY_INP_TMP = 1;
                }
                else if ((int)(new CvTuple(hv_Bold_COPY_INP_TMP.TupleEqual("false"))) != 0)
                {
                    hv_Bold_COPY_INP_TMP = 0;
                }
                else
                {
                    hv_Exception = "Wrong value of control parameter Bold";
                    throw new OpenCvException(hv_Exception);
                }
                if ((int)(new CvTuple(hv_Slant_COPY_INP_TMP.TupleEqual("true"))) != 0)
                {
                    hv_Slant_COPY_INP_TMP = 1;
                }
                else if ((int)(new CvTuple(hv_Slant_COPY_INP_TMP.TupleEqual("false"))) != 0)
                {
                    hv_Slant_COPY_INP_TMP = 0;
                }
                else
                {
                    hv_Exception = "Wrong value of control parameter Slant";
                    throw new OpenCvException(hv_Exception);
                }
                try
                {
                    CvOperatorSet.SetFont(hv_WindowHandle, ((((((("-" + hv_Font_COPY_INP_TMP) + "-") + hv_Size_COPY_INP_TMP) + "-*-") + hv_Slant_COPY_INP_TMP) + "-*-*-") + hv_Bold_COPY_INP_TMP) + "-");
                }
                // catch (Exception) 
                catch (OpenCvException HDevExpDefaultException1)
                {
                    HDevExpDefaultException1.ToCvTuple(out hv_Exception);
                    //throw (Exception)
                }
            }
            else if ((int)(new CvTuple(((hv_OS.TupleSubstr(0, 2))).TupleEqual("Dar"))) != 0)
            {
                //Set font on Mac OS X systems. Since OS X does not have a strict naming
                //scheme for font attributes, we use tables to determine the correct font
                //name.
                hv_SubFamily = 0;
                if ((int)(new CvTuple(hv_Slant_COPY_INP_TMP.TupleEqual("true"))) != 0)
                {
                    hv_SubFamily = hv_SubFamily.TupleBor(1);
                }
                else if ((int)(new CvTuple(hv_Slant_COPY_INP_TMP.TupleNotEqual("false"))) != 0)
                {
                    hv_Exception = "Wrong value of control parameter Slant";
                    throw new OpenCvException(hv_Exception);
                }
                if ((int)(new CvTuple(hv_Bold_COPY_INP_TMP.TupleEqual("true"))) != 0)
                {
                    hv_SubFamily = hv_SubFamily.TupleBor(2);
                }
                else if ((int)(new CvTuple(hv_Bold_COPY_INP_TMP.TupleNotEqual("false"))) != 0)
                {
                    hv_Exception = "Wrong value of control parameter Bold";
                    throw new OpenCvException(hv_Exception);
                }
                if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("mono"))) != 0)
                {
                    hv_Fonts = new CvTuple();
                    hv_Fonts[0] = "Menlo-Regular";
                    hv_Fonts[1] = "Menlo-Italic";
                    hv_Fonts[2] = "Menlo-Bold";
                    hv_Fonts[3] = "Menlo-BoldItalic";
                }
                else if ((int)((new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("Courier"))).TupleOr(
                    new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("courier")))) != 0)
                {
                    hv_Fonts = new CvTuple();
                    hv_Fonts[0] = "CourierNewPSMT";
                    hv_Fonts[1] = "CourierNewPS-ItalicMT";
                    hv_Fonts[2] = "CourierNewPS-BoldMT";
                    hv_Fonts[3] = "CourierNewPS-BoldItalicMT";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("sans"))) != 0)
                {
                    hv_Fonts = new CvTuple();
                    hv_Fonts[0] = "ArialMT";
                    hv_Fonts[1] = "Arial-ItalicMT";
                    hv_Fonts[2] = "Arial-BoldMT";
                    hv_Fonts[3] = "Arial-BoldItalicMT";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("serif"))) != 0)
                {
                    hv_Fonts = new CvTuple();
                    hv_Fonts[0] = "TimesNewRomanPSMT";
                    hv_Fonts[1] = "TimesNewRomanPS-ItalicMT";
                    hv_Fonts[2] = "TimesNewRomanPS-BoldMT";
                    hv_Fonts[3] = "TimesNewRomanPS-BoldItalicMT";
                }
                else
                {
                    //Attempt to figure out which of the fonts installed on the system
                    //the user could have meant.
                    CvOperatorSet.QueryFont(hv_WindowHandle, out hv_SystemFonts);
                    hv_Fonts = new CvTuple();
                    hv_Fonts = hv_Fonts.TupleConcat(hv_Font_COPY_INP_TMP);
                    hv_Fonts = hv_Fonts.TupleConcat(hv_Font_COPY_INP_TMP);
                    hv_Fonts = hv_Fonts.TupleConcat(hv_Font_COPY_INP_TMP);
                    hv_Fonts = hv_Fonts.TupleConcat(hv_Font_COPY_INP_TMP);
                    hv_Guess = new CvTuple();
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP);
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-Regular");
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "MT");
                    for (hv_I = 0; (int)hv_I <= (int)((new CvTuple(hv_Guess.TupleLength())) - 1); hv_I = (int)hv_I + 1)
                    {
                        CvOperatorSet.TupleFind(hv_SystemFonts, hv_Guess.TupleSelect(hv_I), out hv_Index);
                        if ((int)(new CvTuple(hv_Index.TupleNotEqual(-1))) != 0)
                        {
                            if (hv_Fonts == null)
                                hv_Fonts = new CvTuple();
                            hv_Fonts[0] = hv_Guess.TupleSelect(hv_I);
                            break;
                        }
                    }
                    //Guess name of slanted font
                    hv_Guess = new CvTuple();
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-Italic");
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-ItalicMT");
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-Oblique");
                    for (hv_I = 0; (int)hv_I <= (int)((new CvTuple(hv_Guess.TupleLength())) - 1); hv_I = (int)hv_I + 1)
                    {
                        CvOperatorSet.TupleFind(hv_SystemFonts, hv_Guess.TupleSelect(hv_I), out hv_Index);
                        if ((int)(new CvTuple(hv_Index.TupleNotEqual(-1))) != 0)
                        {
                            if (hv_Fonts == null)
                                hv_Fonts = new CvTuple();
                            hv_Fonts[1] = hv_Guess.TupleSelect(hv_I);
                            break;
                        }
                    }
                    //Guess name of bold font
                    hv_Guess = new CvTuple();
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-Bold");
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-BoldMT");
                    for (hv_I = 0; (int)hv_I <= (int)((new CvTuple(hv_Guess.TupleLength())) - 1); hv_I = (int)hv_I + 1)
                    {
                        CvOperatorSet.TupleFind(hv_SystemFonts, hv_Guess.TupleSelect(hv_I), out hv_Index);
                        if ((int)(new CvTuple(hv_Index.TupleNotEqual(-1))) != 0)
                        {
                            if (hv_Fonts == null)
                                hv_Fonts = new CvTuple();
                            hv_Fonts[2] = hv_Guess.TupleSelect(hv_I);
                            break;
                        }
                    }
                    //Guess name of bold slanted font
                    hv_Guess = new CvTuple();
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-BoldItalic");
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-BoldItalicMT");
                    hv_Guess = hv_Guess.TupleConcat(hv_Font_COPY_INP_TMP + "-BoldOblique");
                    for (hv_I = 0; (int)hv_I <= (int)((new CvTuple(hv_Guess.TupleLength())) - 1); hv_I = (int)hv_I + 1)
                    {
                        CvOperatorSet.TupleFind(hv_SystemFonts, hv_Guess.TupleSelect(hv_I), out hv_Index);
                        if ((int)(new CvTuple(hv_Index.TupleNotEqual(-1))) != 0)
                        {
                            if (hv_Fonts == null)
                                hv_Fonts = new CvTuple();
                            hv_Fonts[3] = hv_Guess.TupleSelect(hv_I);
                            break;
                        }
                    }
                }
                hv_Font_COPY_INP_TMP = hv_Fonts.TupleSelect(hv_SubFamily);
                try
                {
                    CvOperatorSet.SetFont(hv_WindowHandle, (hv_Font_COPY_INP_TMP + "-") + hv_Size_COPY_INP_TMP);
                }
                // catch (Exception) 
                catch (OpenCvException HDevExpDefaultException1)
                {
                    HDevExpDefaultException1.ToCvTuple(out hv_Exception);
                    //throw (Exception)
                }
            }
            else
            {
                //Set font for UNIX systems
                hv_Size_COPY_INP_TMP = hv_Size_COPY_INP_TMP * 1.25;
                hv_AllowedFontSizes = new CvTuple();
                hv_AllowedFontSizes[0] = 11;
                hv_AllowedFontSizes[1] = 14;
                hv_AllowedFontSizes[2] = 17;
                hv_AllowedFontSizes[3] = 20;
                hv_AllowedFontSizes[4] = 25;
                hv_AllowedFontSizes[5] = 34;
                if ((int)(new CvTuple(((hv_AllowedFontSizes.TupleFind(hv_Size_COPY_INP_TMP))).TupleEqual(
                    -1))) != 0)
                {
                    hv_Distances = ((hv_AllowedFontSizes - hv_Size_COPY_INP_TMP)).TupleAbs();
                    CvOperatorSet.TupleSortIndex(hv_Distances, out hv_Indices);
                    hv_Size_COPY_INP_TMP = hv_AllowedFontSizes.TupleSelect(hv_Indices.TupleSelect(
                        0));
                }
                if ((int)((new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("mono"))).TupleOr(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual(
                    "Courier")))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "courier";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("sans"))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "helvetica";
                }
                else if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("serif"))) != 0)
                {
                    hv_Font_COPY_INP_TMP = "times";
                }
                if ((int)(new CvTuple(hv_Bold_COPY_INP_TMP.TupleEqual("true"))) != 0)
                {
                    hv_Bold_COPY_INP_TMP = "bold";
                }
                else if ((int)(new CvTuple(hv_Bold_COPY_INP_TMP.TupleEqual("false"))) != 0)
                {
                    hv_Bold_COPY_INP_TMP = "medium";
                }
                else
                {
                    hv_Exception = "Wrong value of control parameter Bold";
                    throw new OpenCvException(hv_Exception);
                }
                if ((int)(new CvTuple(hv_Slant_COPY_INP_TMP.TupleEqual("true"))) != 0)
                {
                    if ((int)(new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("times"))) != 0)
                    {
                        hv_Slant_COPY_INP_TMP = "i";
                    }
                    else
                    {
                        hv_Slant_COPY_INP_TMP = "o";
                    }
                }
                else if ((int)(new CvTuple(hv_Slant_COPY_INP_TMP.TupleEqual("false"))) != 0)
                {
                    hv_Slant_COPY_INP_TMP = "r";
                }
                else
                {
                    hv_Exception = "Wrong value of control parameter Slant";
                    throw new OpenCvException(hv_Exception);
                }
                try
                {
                    CvOperatorSet.SetFont(hv_WindowHandle, ((((((("-adobe-" + hv_Font_COPY_INP_TMP) + "-") + hv_Bold_COPY_INP_TMP) + "-") + hv_Slant_COPY_INP_TMP) + "-normal-*-") + hv_Size_COPY_INP_TMP) + "-*-*-*-*-*-*-*");
                }
                // catch (Exception) 
                catch (OpenCvException HDevExpDefaultException1)
                {
                    HDevExpDefaultException1.ToCvTuple(out hv_Exception);
                    if ((int)((new CvTuple(((hv_OS.TupleSubstr(0, 4))).TupleEqual("Linux"))).TupleAnd(
                        new CvTuple(hv_Font_COPY_INP_TMP.TupleEqual("courier")))) != 0)
                    {
                        CvOperatorSet.QueryFont(hv_WindowHandle, out hv_Fonts);
                        hv_FontSelRegexp = (("^-[^-]*-[^-]*[Cc]ourier[^-]*-" + hv_Bold_COPY_INP_TMP) + "-") + hv_Slant_COPY_INP_TMP;
                        hv_FontsCourier = ((hv_Fonts.TupleRegexpSelect(hv_FontSelRegexp))).TupleRegexpMatch(
                            hv_FontSelRegexp);
                        if ((int)(new CvTuple((new CvTuple(hv_FontsCourier.TupleLength())).TupleEqual(
                            0))) != 0)
                        {
                            hv_Exception = "Wrong font name";
                            //throw (Exception)
                        }
                        else
                        {
                            try
                            {
                                CvOperatorSet.SetFont(hv_WindowHandle, (((hv_FontsCourier.TupleSelect(
                                    0)) + "-normal-*-") + hv_Size_COPY_INP_TMP) + "-*-*-*-*-*-*-*");
                            }
                            // catch (Exception) 
                            catch (OpenCvException HDevExpDefaultException2)
                            {
                                HDevExpDefaultException2.ToCvTuple(out hv_Exception);
                                //throw (Exception)
                            }
                        }
                    }
                    //throw (Exception)
                }
            }
            // dev_set_preferences(...); only in hdevelop

            return;
        }
    }//end of class
}
