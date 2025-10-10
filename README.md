# -C-OpenCV-
独立设计并开发了一套模拟工业质检场景的上位机软件，旨在自动识别并标注轴承表面的常见缺陷（如划痕、污点）。


### 效果展示 🖼️

| 输入 (Original Image) | 输出 (Processed Image with Detections) |
| :---: | :---: |
| ![原始轴承图像](BearingDefectDetector/results/original.jpg) | ![处理后的轴承图像](BearingDefectDetector/results/processed.jpg) |

**检测报告 (Detection Report):**

您可以点击链接查看由程序自动生成的详细PDF报告：
➡️ **[查看 BearingDefectReport.pdf](BearingDefectDetector/results/BearingDefectReport.pdf)**


## ✨ 功能特点
- **图像加载**: 支持加载 JPG, PNG, BMP 等常见格式的轴承图像。
- **缺陷检测**: 内置基于 OpenCV 的缺陷识别算法，能自动标记疑似缺陷区域。
- **参数可调**: 用户可通过图形界面直观地调整高斯模糊核、Canny 边缘检测阈值等核心参数。
- **报告生成**: 可一键生成包含原始图像、处理后图像及缺陷统计的专业 PDF 检测报告。


## 🛠️ 技术栈
- **语言**: C#
- **框架**: .NET & WPF
- **核心库**: OpenCvSharp 4.x
- **报告生成**: LaTeX (依赖 MiKTeX 或 TeX Live)


## 🚀 如何使用
1. 克隆或下载本仓库到本地。
2. 使用 Visual Studio 2022 (或更高版本) 打开 `.sln` 解决方案文件。
3. 编译并运行项目。
4. **注意**: PDF 报告生成功能依赖于本地已安装的 LaTeX 环境 (例如 MiKTeX)。
