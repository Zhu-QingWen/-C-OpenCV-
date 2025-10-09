using System;
using System.Drawing;
using System.Windows;
using System.Windows.Interop; // 包含Imaging
using System.Windows.Media; // 包含Int32Rect
using System.Windows.Media.Imaging; // 包含BitmapSizeOptions
using Microsoft.Win32; // 用于文件对话框
using OpenCvSharp; // OpenCV核心
using OpenCvSharp.Extensions; // 包含BitmapConverter
using System.Runtime.InteropServices; // 包含DllImport

namespace BearingDefectDetector
{
    public partial class MainWindow : global::System.Windows.Window
    {
        private Mat? originalImage = null; // 可为空的Mat
        private Mat? processedImage = null; // 可为空的Mat

        public MainWindow()
        {
            InitializeComponent();
        }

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
                else
                {
                    MessageBox.Show("处理后图像为空，请检查算法。");
                }
            }
            catch (OpenCvSharp.OpenCVException ex)
            {
                MessageBox.Show($"OpenCV错误: {ex.Message}");
                Console.WriteLine($"OpenCV错误详情: {ex}");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"检测出错: {ex.Message}");
                Console.WriteLine($"异常详情: {ex}");
            }
        }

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
                MessageBox.Show("报告已生成并保存到桌面！");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"生成报告出错: {ex.Message}");
            }
        }

        private void DisplayImage(Mat image)
        {
            if (image == null || image.Empty()) return;
            using (var bitmap = OpenCvSharp.Extensions.BitmapConverter.ToBitmap(image))
            {
                var hBitmap = bitmap.GetHbitmap();
                try
                {
                    var bitmapSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        System.Windows.Int32Rect.Empty,
                        System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    ImageDisplay.Source = bitmapSource;
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
        }

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr hObject);

        private void ProcessDefects()
        {
            using (Mat grayImage = new Mat())
            {
                Cv2.CvtColor(processedImage, grayImage, ColorConversionCodes.BGR2GRAY);
                Cv2.ConvertScaleAbs(grayImage, grayImage, 2, 0);
                using (Mat blurredImage = new Mat())
                {
                    int kernelSize = (int)GaussianKernelSize.Value;
                    if (kernelSize % 2 == 0) kernelSize++; // 强制奇数
                    Cv2.GaussianBlur(grayImage, blurredImage, new OpenCvSharp.Size(kernelSize, kernelSize), 1.0);
                    using (Mat edges = new Mat())
                    {
                        Cv2.Canny(blurredImage, edges, CannyLowThreshold.Value, CannyHighThreshold.Value);
                        Console.WriteLine($"Canny边缘检测完成，边缘图像大小: {edges.Size()}");
                        OpenCvSharp.Point[][] contours;
                        HierarchyIndex[] hierarchy;
                        Cv2.FindContours(edges, out contours, out hierarchy, RetrievalModes.List, ContourApproximationModes.ApproxSimple);
                        Console.WriteLine($"找到{contours.Length}个轮廓");
                        foreach (var contour in contours)
                        {
                            double area = Cv2.ContourArea(contour);
                            if (area > 50 && area < 5000) // 面积筛选，只保留面积在50到5000之间的区域
                            {
                                var rect = Cv2.BoundingRect(contour);
                                Cv2.Rectangle(processedImage, rect, Scalar.Red, 2);
                            }
                        }
                    }
                }
            }
        }

        private void SaveReport()
        {
            string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            string filePath = System.IO.Path.Combine(desktopPath, "BearingDefectReport.tex");

            using (System.IO.StreamWriter writer = new System.IO.StreamWriter(filePath))
            {
                writer.WriteLine(@"\documentclass[a4paper,12pt]{article}");
                writer.WriteLine(@"\usepackage{ctex}");  // 添加此行以支持中文
                writer.WriteLine(@"\usepackage{graphicx}");
                writer.WriteLine(@"\usepackage[utf8]{inputenc}");
                writer.WriteLine(@"\usepackage{geometry}");
                writer.WriteLine(@"\geometry{margin=1in}");
                writer.WriteLine(@"\title{Bearing Defect Detection Report}");
                writer.WriteLine(@"\author{BearingDefectDetector}");
                writer.WriteLine(@"\date{\today}");
                writer.WriteLine(@"\begin{document}");
                writer.WriteLine(@"\maketitle");
                writer.WriteLine(@"\section{检测结果}");

                string originalPath = System.IO.Path.Combine(desktopPath, "original.jpg");
                Cv2.ImWrite(originalPath, originalImage);
                writer.WriteLine(@"\subsection{原始图像}");
                writer.WriteLine(@"\includegraphics[width=0.8\textwidth]{" + originalPath.Replace('\\', '/') + "}");
               

                string processedPath = System.IO.Path.Combine(desktopPath, "processed.jpg");
                Cv2.ImWrite(processedPath, processedImage);
                writer.WriteLine(@"\subsection{处理后图像}");
                writer.WriteLine(@"\includegraphics[width=0.8\textwidth]{" + processedPath.Replace('\\', '/') + "}");

                using (Mat grayImage = new Mat())
                {
                    Cv2.CvtColor(processedImage, grayImage, ColorConversionCodes.BGR2GRAY);
                    using (Mat blurredImage = new Mat())
                    {
                        Cv2.GaussianBlur(grayImage, blurredImage, new OpenCvSharp.Size(5, 5), 1.0);
                        using (Mat edges = new Mat())
                        {
                            Cv2.Canny(blurredImage, edges, 50, 150);
                            OpenCvSharp.Point[][] contours;
                            HierarchyIndex[] hierarchy;
                            Cv2.FindContours(edges, out contours, out hierarchy, RetrievalModes.List, ContourApproximationModes.ApproxSimple);
                            writer.WriteLine(@"\subsection{缺陷统计}");
                            writer.WriteLine(@"\begin{itemize}");
                            writer.WriteLine(@"\item 检测到 " + contours.Length + " 个缺陷区域。");
                            foreach (var contour in contours)
                            {
                                if (contour.Length > 30)
                                {
                                    var rect = Cv2.BoundingRect(contour);
                                    writer.WriteLine(@"\item 缺陷位置: x=" + rect.X + ", y=" + rect.Y + ", 宽度=" + rect.Width + ", 高度=" + rect.Height);
                                }
                            }
                            writer.WriteLine(@"\end{itemize}");
                        }
                    }
                }

                writer.WriteLine(@"\end{document}");
            }

            var startInfo = new System.Diagnostics.ProcessStartInfo
            {
                FileName = "latexmk",
                Arguments = "-pdf \"" + filePath + "\"",
                WorkingDirectory = desktopPath,
                CreateNoWindow = true,
                WindowStyle = System.Diagnostics.ProcessWindowStyle.Hidden
            };

            System.Diagnostics.Process.Start(startInfo);
        }
    }
}