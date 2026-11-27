using System.Windows;
using VM.Start.Core;
using Plugin.Coordinate.ViewModels;
using VM.OpenCv;
using VM.Start.Common.Provide;
using VM.Start.Models;
using VM.Start.Services;
using OpenCvDotNet;

namespace Plugin.Coordinate.Views
{
    /// <summary>
    /// GrabImageModuleView.xaml 的交互逻辑
    /// </summary>
    public partial class CoordinateView : ModuleViewBase
    {
        public CoordinateView()
        {
            InitializeComponent();
        }
        private void btnCancel_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

    }

}