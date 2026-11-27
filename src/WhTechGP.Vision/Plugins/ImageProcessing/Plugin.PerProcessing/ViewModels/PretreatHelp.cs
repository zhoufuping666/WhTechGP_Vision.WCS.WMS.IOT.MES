//using CPublicDefine;
using OpenCvDotNet;
using Plugin.PerProcessing.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using VM.Start.Models;
//using VisionCore.core;

namespace Plugin.PerProcessing.ViewModels
{
    [Serializable]
    public  class PretreatHelp
    {
        #region 图像调整
        /// <summary>
        /// 彩色图转灰度图
        /// </summary>
        public void TransImage(CvImage inImage, out CvImage outImage, eTransImageType ImageType, eTransImageChannel Channel)
        {
            outImage = new CvImage();
            CvObject Temp1 = new CvObject(); Temp1.GenEmptyObj(); Temp1.Dispose();
            CvObject Temp2 = new CvObject(); Temp2.GenEmptyObj(); Temp2.Dispose();
            CvObject Temp3 = new CvObject(); Temp3.GenEmptyObj(); Temp3.Dispose();
            CvObject Image1 = new CvObject(); Image1.GenEmptyObj(); Image1.Dispose();
            CvObject Image2 = new CvObject(); Image2.GenEmptyObj(); Image2.Dispose();
            CvObject Image3 = new CvObject(); Image3.GenEmptyObj(); Image3.Dispose();
            switch (ImageType)
            {
                //case eTransImageType.通用比例转换:
                //    CvOperatorSet.Decompose3(inImage, out Temp1, out Temp2, out Temp3);
                //    CvOperatorSet.TransFromRgb(Temp1, Temp2, Temp3, out Image1, out Image2, out Image3, "cielab");
                //    break;
                case eTransImageType.通用比例转换:
                case eTransImageType.RGB:
                    CvOperatorSet.Decompose3(inImage, out Image1, out Image2, out Image3);
                    break;
                case eTransImageType.HSV:
                    CvOperatorSet.Decompose3(inImage, out Temp1, out Temp2, out Temp3);
                    CvOperatorSet.TransFromRgb(Temp1, Temp2, Temp3,out Image1,out Image2,out Image3,"hsv");
                    break;
                case eTransImageType.HSI:
                case eTransImageType.YUV:
                    CvOperatorSet.Decompose3(inImage, out Temp1, out Temp2, out Temp3);
                    CvOperatorSet.TransFromRgb(Temp1, Temp2, Temp3, out Image1, out Image2, out Image3, "hsi"); 
                    break;
                //case eTransImageType.YUV:
                //    CvOperatorSet.Decompose3(inImage, out Temp1, out Temp2, out Temp3);
                //    CvOperatorSet.TransFromRgb(Temp1, Temp2, Temp3, out Image1, out Image2, out Image3, "'yuv'");
                //    break;
                default:
                    break;
            }
            switch (Channel)
            {
                case eTransImageChannel.第一通道:
                    outImage = new CvImage(Image1);
                    break;
                case eTransImageChannel.第二通道:
                    outImage = new CvImage(Image2);
                    break;
                case eTransImageChannel.第三通道:
                    outImage = new CvImage(Image3);
                    break;
                default:
                    break;
            }
            Temp1.Dispose();
            Temp2.Dispose();
            Temp3.Dispose();
            Image1.Dispose();
            Image2.Dispose();
            Image3.Dispose();
        }
        /// <summary>
        ///图像镜像
        /// </summary>
        /// mirror_image(Image : ImageMirror : Mode : )
        /// rotate_image (Image, ImageRotate, -OrientationAngle / rad(180) * 180, 'constant')
        /// List of values: 'bicubic', 'bilinear', 'constant', 'nearest_neighbor', 'weighted'
        public void MirrorImage(CvImage inImage, out CvImage outImage, eMirrorImageType W)
        {
            //CvOperatorSet.MirrorImage(inImage, out CvObject imageMirror, W);

            String mode = "";
            switch (W)
            {
                case eMirrorImageType.水平镜像:
                    mode = "column";
                    break;
                case eMirrorImageType.垂直镜像:
                    mode = "row";
                    break;
                case eMirrorImageType.对角镜像:
                    mode = "diagonal";
                    break;
            }
            outImage = inImage.MirrorImage(mode);
        }
        /// <summary>
        /// 图像旋转
        /// </summary>
        /// rotate_image(Image : ImageRotate : Phi, Interpolation : )
        public void RotateImage(CvImage inImage, out CvImage outImage, eRotateImageAngle angle)
        {
            //CvOperatorSet.RotateImage(inImage, out CvObject imageMirror, angle.ToString(), "constant");
            double a = 0;
            switch (angle)
            {
                case eRotateImageAngle._90:
                    a = 90;
                    break;
                case eRotateImageAngle._180:
                    a = 180;
                    break;
                case eRotateImageAngle._270:
                    a = 270;
                    break;
            }
            outImage = inImage.RotateImage(a, "constant");
        }
        /// <summary>
        /// 修改图像尺寸
        /// </summary>
        /// change_format(Image : ImagePart : Width, Height : )
        public void ChangeFormat(CvImage inImage, out CvImage outImage, int W, int H)
        {
            //CvOperatorSet.ChangeFormat(inImage, out CvObject imageMirror, W, H);
            outImage = inImage.ChangeFormat(W, H);
        }
        #endregion
        #region 滤波
        /// <summary>
        /// 均值滤波
        /// </summary>
        /// mean_image(Image : ImageMean : MaskWidth, MaskHeight : )
        public void MeanImage(CvImage inImage, out CvImage outImage, int W, int H)
        {
            //CvOperatorSet.MeanImage( inImage, out CvObject region, W, H);
            outImage = inImage.MeanImage(W, H);
        }
        /// <summary>
        /// 中值滤波
        /// </summary>
        /// median_image(Image : ImageMedian : MaskType, Radius, Margin : )
        public void MedianImage(CvImage inImage, out CvImage outImage, int radius, int margin)
        {
            //CvOperatorSet.MedianImage(inImage, out CvObject imageMedian, "square", radius, margin);
            outImage = inImage.MedianImage("square",radius,margin);
        }
        /// <summary>
        /// 高斯滤波
        /// </summary>
        /// gauss_image(Image : ImageGauss : Size : )
        public void GaussImage(CvImage inImage, out CvImage outImage, int Size)
        {
            //CvOperatorSet.GaussImage(inImage, out CvObject ImageGauss, Size);
            outImage = inImage.GaussImage(Size);
        }
        #endregion
        #region 形态学运算
        /// <summary>
        /// 灰度膨胀 
        /// </summary>
        /// gray_dilation(Image,SE :ImageDilation : : ) 灰度值膨胀   对灰度值进行操作而不是区域结构操作
        public void GrayDilation(CvImage inImage, out CvImage outImage, int W, int H)
        {
            //CvOperatorSet.GrayDilationRect(inImage, out CvObject ImageGauss, W, H);
            outImage = inImage.GrayDilationRect(H, W);
        }
        /// <summary>
        /// 灰度腐蚀 
        /// </summary>
        /// gray_erosion(Image,SE :ImageErosion : : ) 灰度值腐蚀
        public void GrayErosion(CvImage inImage, out CvImage outImage,int W, int H)
        {
            //CvOperatorSet.GrayErosionRect(inImage, out CvObject ImageGauss, W, H);
            outImage = inImage.GrayErosionRect(H, W);
        }
        #endregion
        #region 图像增强
        /// <summary>
        /// 图像锐化 
        /// </summary>
        /// emphasize(Image : ImageEmphasize : MaskWidth, MaskHeight, Factor : )201
        public void EmphaSize(CvImage inImage,out CvImage outImage, int W, int H, double Comp)
        {
            //CvOperatorSet.Emphasize(inImage, out CvObject imageEmphasize, W, H, Comp);
            outImage = inImage.Emphasize(W, H, Comp);
        }
        /// <summary>
        /// 增加图像对比度
        /// </summary>
        ///illuminate(Image : ImageIlluminate : MaskWidth, MaskHeight, Factor : )
        public void Illuminate(CvImage inImage, out CvImage outImage, int W, int H, double Comp)
        {
            //CvOperatorSet.Illuminate(inImage, out CvObject ImageIlluminate, W, H, Comp);
            outImage = inImage.Illuminate(W, H, Comp);
        }
        /// <summary>
        /// 图像亮度调节
        /// </summary>
        /// min_max_gray(Regions, Image : : Percent : Min, Max, Range)确定区域最大最小灰度值
        ///scale_image (ImageReduced, ImageScaled, 255 / Range, -Min * 255 / Range)
        public void ScaleImage(CvImage inImage, out CvImage outImage, double mult, double add)
        {
            //CvOperatorSet.ScaleImage(inImage, out CvObject ImageIlluminate, W, H);
            outImage = inImage.ScaleImage(mult, add);
        }
        /// <summary>
        /// 灰度开运算
        /// </summary>
        /// opening_rectangle1(Region : RegionOpening : Width, Height : )打开区域
        public void Opening(CvImage inImage, out CvImage outImage, int W, int H)
        {
            //CvOperatorSet.GrayOpeningRect(inImage, out CvObject ImageGauss, W, H);
            outImage = inImage.GrayOpeningRect(H, W);
        }
        /// <summary>
        /// 灰度闭运算
        /// </summary>
        /// closing_rectangle1(Region : RegionClosing : Width, Height : )关闭一个区域。
        public void Closing(CvImage inImage, out CvImage outImage, int W, int H)
        {
            //CvOperatorSet.GrayClosingRect(inImage, out CvObject ImageGauss, W, H);
            outImage = inImage.GrayClosingRect(H, W);
        }
        /// <summary>
        /// 反转图像-颜色取反
        /// </summary>
        /// invert_image(Image : ImageInvert : : )
        public void InvertImage(CvImage inImage, out CvImage outImage, bool A)
        {
                if (!A)
                {
                    //  CvOperatorSet.InvertImage(inImage, out imageInvert);
                    outImage = inImage.InvertImage();
                }
                else
                {
                    outImage = inImage;
                }
        }
        #endregion     
        #region 二值化
        /// <summary>
        /// 二值化
        /// </summary>
        /// <param name="LowThreshold">低阈值</param>
        /// <param name="HeighThreshold">高阈值</param>
        /// <param name="IsReverse">是否反色</param>
        /// <exception cref="ex">异常抛出</exception>
        public void Threshold(CvImage inImage, out CvImage outImage, double LowThreshold, double HeighThreshold, bool IsReverse)
        {
            try
            {
                //区域处理
                CvObject ho_Regions, ho_Image_out1, ho_Image_out2;
                CvTuple hv_Width = new CvTuple(), hv_Height = new CvTuple();
                CvOperatorSet.Threshold(inImage, out ho_Regions, LowThreshold, HeighThreshold);
                if (IsReverse)
                {
                    CvOperatorSet.GetImageSize(inImage, out hv_Width, out hv_Height);
                    CvOperatorSet.GenImageConst(out ho_Image_out1, "byte", hv_Width, hv_Height);
                    CvOperatorSet.OverpaintRegion(ho_Image_out1, ho_Regions, 255, "fill");
                    CvOperatorSet.GenImageProto(ho_Image_out1, out ho_Image_out2, 255);
                    CvOperatorSet.OverpaintRegion(ho_Image_out2, ho_Regions, 0, "fill");
                }
                else
                {
                    CvOperatorSet.GetImageSize(inImage, out hv_Width, out hv_Height);
                    CvOperatorSet.GenImageConst(out ho_Image_out1, "byte", hv_Width, hv_Height);
                    CvOperatorSet.OverpaintRegion(ho_Image_out1, ho_Regions, 0, "fill");
                    CvOperatorSet.GenImageProto(ho_Image_out1, out ho_Image_out2, 0);
                    CvOperatorSet.OverpaintRegion(ho_Image_out2, ho_Regions, 255, "fill");
                }
                outImage = new CvImage(ho_Image_out2);
                return;
            }
            catch (Exception ex)
            {
                outImage = inImage;
                Debug.Write(ex.Message);
            }
        }
        /// <summary>
        /// 均值二值化
        /// </summary>
        /// <param name="Width">宽度</param>
        /// <param name="Height">高度</param>
        /// <param name="Skew">偏移</param>
        /// <param name="Type">类型</param>
        /// <exception cref="ex"> 
        ///var_threshold(Image : Region : MaskWidth, MaskHeight, StdDevScale, AbsThreshold, LightDark : )
        public void VarThreshold(CvImage inImage, out CvImage outImage, double VarWidth, double VarHeight, double VarSkew, eVarThresholdType varType)
        {
            try
            {
                CvObject ho_Regions, ho_Image_out1, ho_Image_out2;
                CvTuple hv_Width = new CvTuple(), hv_Height = new CvTuple();
                string VarType = "";
                switch (varType)
                {
                    case eVarThresholdType.等于:
                        VarType = "equal";
                        break;
                    case eVarThresholdType.不等于:
                        VarType = "not_equal";
                        break;
                    case eVarThresholdType.小于等于:
                        VarType = "dark";
                        break;
                    case eVarThresholdType.大于等于:
                        VarType = "light";
                        break;
                }
                CvOperatorSet.VarThreshold(inImage, out ho_Regions, VarWidth, VarHeight, VarSkew / 100, 30, VarType);
                CvOperatorSet.GetImageSize(inImage, out hv_Width, out hv_Height);
                CvOperatorSet.GenImageConst(out ho_Image_out1, "byte", hv_Width, hv_Height);
                CvOperatorSet.OverpaintRegion(ho_Image_out1, ho_Regions, 0, "fill");
                CvOperatorSet.GenImageProto(ho_Image_out1, out ho_Image_out2, 0);
                CvOperatorSet.OverpaintRegion(ho_Image_out2, ho_Regions, 255, "fill");
                outImage = new CvImage(ho_Image_out2);
            }
            catch (Exception ex)
            {
                outImage = inImage;
                Debug.Write(ex.Message);
            }
        }
        #endregion
    }
}