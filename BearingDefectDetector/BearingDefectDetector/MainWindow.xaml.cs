using System;
using System.Collections.Generic;
using System.ComponentModel; // 用于捕获 Win32Exception
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using System.Runtime.InteropServices;
using System.Diagnostics;

// 类型别名，用于解决 OpenCvSharp 和 System.Windows/System.Drawing 之间的命名冲突
using Rect = OpenCvSharp.Rect;
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;

namespace BearingDefectDetector
{
    /// <summary>
    /// 轴承缺陷检测器的主窗口交互逻辑
    /// </summary>
    public partial class MainWindow : System.Windows.Window
    {
        private Mat? originalImage = null;
        private Mat? processedImage = null;

        /// <summary>
        /// MainWindow 类的构造函数，用于初始化窗口组件。
        /// </summary>
        public MainWindow()
        {
            InitializeComponent();
        }

        /// <summary>
        /// “加载图像”按钮的点击事件处理程序。
        /// 弹出文件选择对话框，让用户选择图像文件进行加载和显示。
        /// </summary>
        private void LoadImage_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog openFileDialog = new OpenFileDialog();
            openFileDialog.Filter = "Image Files (*.jpg;*.png;*.bmp)|*.jpg;*.png;*.bmp|All Files (*.*)|*.*";
            if (openFileDialog.ShowDialog() == true)
            {
                try
                {
                    originalImage = Cv2.ImRead(openFileDialog.FileName, ImreadModes.Color);
                    if (originalImage.Empty())
                    {
                        MessageBox.Show("无法加载图像，请检查文件路径。");
                        return;
                    }
                    DisplayImage(originalImage);
                    ResultText.Text = "图像加载成功，点击'开始检测'进行缺陷分析。";
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"加载图像出错: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// “开始检测”按钮的点击事件处理程序。
        /// 触发核心的缺陷检测流程，并在界面上显示处理后的结果。
        /// </summary>
        private void DetectDefects_Click(object sender, RoutedEventArgs e)
        {
            if (originalImage == null || originalImage.Empty())
            {
                MessageBox.Show("请先加载图像！");
                return;
            }

            try
            {
                processedImage = originalImage.Clone();
                if (processedImage == null)
                {
                    MessageBox.Show("图像克隆失败，内存不足。");
                    return;
                }

                ProcessDefects();

                if (processedImage != null)
                {
                    DisplayImage(processedImage);
                    ResultText.Text = "缺陷检测完成，检测结果已显示。";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"检测出错: {ex.Message}");
            }
        }

        /// <summary>
        /// “生成报告”按钮的点击事件处理程序。
        /// 触发生成PDF报告的流程，并包含对 LaTeX 环境是否存在的错误处理。
        /// </summary>
        private void GenerateReport_Click(object sender, RoutedEventArgs e)
        {
            if (originalImage == null || originalImage.Empty() || processedImage == null || processedImage.Empty())
            {
                MessageBox.Show("请先加载图像并进行缺陷检测！");
                return;
            }

            try
            {
                SaveReport();
                MessageBox.Show("报告已成功生成到您的桌面！");
            }
            catch (Win32Exception winEx)
            {
                if (winEx.NativeErrorCode == 2)
                {
                    MessageBox.Show(
                        "错误：未在您的系统中找到 'latexmk.exe'。\n\n请确保您已正确安装 LaTeX 环境 (如 MiKTeX 或 TeX Live) 并将其添加到了系统 PATH 中。",
                        "LaTeX 环境未找到",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                else
                {
                    MessageBox.Show($"生成报告时发生系统错误: {winEx.Message}");
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"生成报告出错: {ex.Message}");
            }
        }

        /// <summary>
        /// 分析给定的输入图像，返回一个包含所有检测到的缺陷信息的列表。
        /// 这是所有缺陷检测逻辑的核心，可被界面显示和报告生成功能重用。
        /// </summary>
        /// <param name="inputImage">需要进行缺陷检测的原始图像 (Mat格式)。</param>
        /// <returns>一个元组列表，每个元组包含一个缺陷的边界矩形(Rect)和面积(double)。</returns>
        private List<(Rect BoundingBox, double Area)> FindDefects(Mat inputImage)
        {
            var defects = new List<(Rect BoundingBox, double Area)>();
            if (inputImage == null || inputImage.Empty())
            {
                return defects;
            }

            double minArea = MinAreaSlider.Value;
            double maxArea = MaxAreaSlider.Value;
            double minAspectRatio = MinAspectRatioSlider.Value;
            double maxAspectRatio = MaxAspectRatioSlider.Value;
            int morphIterations = (int)MorphIterationsSlider.Value;
            double minCircularity = MinCircularitySlider.Value;

            using (Mat grayImage = new Mat())
            {
                Cv2.CvtColor(inputImage, grayImage, ColorConversionCodes.BGR2GRAY);
                Cv2.ConvertScaleAbs(grayImage, grayImage, 1.2, 0);

                using (Mat blurredImage = new Mat())
                {
                    int kernelSize = (int)GaussianKernelSize.Value;
                    if (kernelSize % 2 == 0) kernelSize++;
                    Cv2.GaussianBlur(grayImage, blurredImage, new Size(kernelSize, kernelSize), 0);

                    using (Mat edges = new Mat())
                    {
                        Cv2.Canny(blurredImage, edges, CannyLowThreshold.Value, CannyHighThreshold.Value);

                        Mat kernel = Cv2.GetStructuringElement(MorphShapes.Rect, new Size(3, 3));
                        Cv2.MorphologyEx(edges, edges, MorphTypes.Close, kernel, iterations: morphIterations);

                        Cv2.FindContours(edges, out Point[][] contours, out HierarchyIndex[] hierarchy, RetrievalModes.External, ContourApproximationModes.ApproxSimple);

                        foreach (var contour in contours)
                        {
                            double area = Cv2.ContourArea(contour);
                            if (area > minArea && area < maxArea)
                            {
                                var rect = Cv2.BoundingRect(contour);
                                double aspectRatio = (double)rect.Width / rect.Height;
                                if (aspectRatio > minAspectRatio && aspectRatio < maxAspectRatio)
                                {
                                    double perimeter = Cv2.ArcLength(contour, true);
                                    if (perimeter > 0)
                                    {
                                        double circularity = 4 * Math.PI * area / (perimeter * perimeter);
                                        if (circularity > minCircularity)
                                        {
                                            defects.Add((BoundingBox: rect, Area: area));
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
            }
            return defects;
        }

        /// <summary>
        /// 编排缺陷检测与可视化流程。
        /// 它调用核心的 FindDefects 方法，然后将检测结果（矩形框）绘制在待显示的图像上。
        /// </summary>
        private void ProcessDefects()
        {
            if (originalImage == null || processedImage == null) return;

            var defects = FindDefects(originalImage);

            foreach (var (boundingBox, area) in defects)
            {
                Cv2.Rectangle(processedImage, boundingBox, Scalar.Red, 2);
            }

            Console.WriteLine($"检测完成，共找到 {defects.Count} 个疑似缺陷。");
        }

        /// <summary>
        /// 编排生成PDF报告的完整流程。
        /// 它调用核心的 FindDefects 方法，将结果写入 LaTeX 文件，并调用外部编译器生成最终的 PDF。
        /// </summary>
        private void SaveReport()
        {
            string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string filePath = Path.Combine(desktopPath, "BearingDefectReport.tex");

            using (var writer = new StreamWriter(filePath))
            {
                // ... (LaTex文件内容的写入过程) ...
                writer.WriteLine(@"\documentclass[a4paper,12pt]{article}");
                writer.WriteLine(@"\usepackage{ctex}");
                writer.WriteLine(@"\usepackage{graphicx}");
                writer.WriteLine(@"\usepackage[utf8]{inputenc}");
                writer.WriteLine(@"\usepackage{geometry}");
                writer.WriteLine(@"\geometry{margin=1in}");
                writer.WriteLine(@"\title{轴承缺陷检测报告 (Bearing Defect Detection Report)}");
                writer.WriteLine(@"\author{BearingDefectDetector}");
                writer.WriteLine(@"\date{\today}");
                writer.WriteLine(@"\begin{document}");
                writer.WriteLine(@"\maketitle");
                writer.WriteLine(@"\section{检测结果}");
                string originalPath = Path.Combine(desktopPath, "original.jpg");
                if (originalImage != null) Cv2.ImWrite(originalPath, originalImage);
                writer.WriteLine(@"\subsection{原始图像}");
                writer.WriteLine(@"\includegraphics[width=0.8\textwidth]{" + originalPath.Replace('\\', '/') + "}");
                string processedPath = Path.Combine(desktopPath, "processed.jpg");
                if (processedImage != null) Cv2.ImWrite(processedPath, processedImage);
                writer.WriteLine(@"\subsection{处理后图像}");
                writer.WriteLine(@"\includegraphics[width=0.8\textwidth]{" + processedPath.Replace('\\', '/') + "}");
                var defects = FindDefects(originalImage);
                writer.WriteLine(@"\subsection{缺陷统计}");
                writer.WriteLine(@"\begin{itemize}");
                int defectCount = 0;
                foreach (var (boundingBox, area) in defects)
                {
                    defectCount++;
                    writer.WriteLine(@"\item 缺陷 " + defectCount + ": 位置 x=" + boundingBox.X + ", y=" + boundingBox.Y + ", 宽=" + boundingBox.Width + ", 高=" + boundingBox.Height + ", 面积=" + area.ToString("F2"));
                }
                writer.WriteLine(@"\vspace{1cm}");
                writer.WriteLine(@"\item \textbf{总结: 共检测到 " + defects.Count + " 个疑似缺陷区域。}");
                writer.WriteLine(@"\end{itemize}");
                writer.WriteLine(@"\end{document}");
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = "latexmk",
                Arguments = "-pdf \"" + filePath + "\"",
                WorkingDirectory = desktopPath,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false // 必须为 false 才能在出错时捕获到 Win32Exception
            };
            Process.Start(startInfo);
        }

        /// <summary>
        /// 导入 Windows GDI32 库的 DeleteObject 方法。
        /// 用于在将 Bitmap 转换为 WPF 的 BitmapSource 后，释放非托管的 GDI 句柄，防止内存泄漏。
        /// </summary>
        /// <param name="hObject">要删除的 GDI 对象的句柄。</param>
        /// <returns>如果函数成功，则返回非零值。</returns>
        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        /// <summary>
        /// 将一个 OpenCvSharp Mat 对象转换为 WPF 可显示的 BitmapSource，并设置给 Image 控件。
        /// </summary>
        /// <param name="image">需要被显示的 Mat 对象。</param>
        private void DisplayImage(Mat image)
        {
            if (image == null || image.Empty()) return;
            using (var bitmap = BitmapConverter.ToBitmap(image))
            {
                var hBitmap = bitmap.GetHbitmap();
                try
                {
                    var bitmapSource = Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        System.Windows.Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    ImageDisplay.Source = bitmapSource;
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
        }
    }
}