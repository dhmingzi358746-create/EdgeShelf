# EdgeShelf 中文项目介绍

## 标题

EdgeShelf，一个能暂存截图、批量拖出文件的 Windows 贴边侧栏

## 简短介绍

EdgeShelf 把截图和待发送文件集中到屏幕右侧。微信截图后自动收纳，不同文件夹的文件可以集中选取、批量拖出。选中多张图片后，还能在本地合并成一个多页 PDF，方便上传到支持 PDF 的 AI 对话或其他软件。支持 Windows 10 / 11 x64，提供便携 ZIP 和单文件 EXE，源码公开，采用非商业许可。

[查看项目](https://github.com/dhmingzi358746-create/EdgeShelf) · [下载最新版](https://github.com/dhmingzi358746-create/EdgeShelf/releases/latest)

## 完整介绍

### 截完图先收好，选齐文件再一起发送

连续截几张图，或从不同文件夹挑文件时，可以先把它们集中到 EdgeShelf，再一次拖到接收软件。

EdgeShelf 是一个运行在 Windows 屏幕右侧的截图与文件暂存工具。平时收起，需要时点击边缘把手展开。拖着文件靠近屏幕边缘，也能让侧栏自动展开。

### 微信截图自动收纳

使用微信 `Alt + A`、Windows `Win + Shift + S` 或 QQ `Ctrl + Alt + A` 截图，图片进入剪贴板后就会自动出现在侧栏中。可以预览、选取多张，再一起拖出。

### 不同文件夹的文件集中发送

将不同目录中的文件和文件夹依次拖入侧栏，框选或按 `Ctrl + A` 全选，再从已选卡片拖出整组。目标软件需要支持 Windows 文件拖放。

手动拖入的文件保留在原位置，侧栏只记录路径。移动或删除源文件可能使对应条目失效。

### 多张图片合并成一个 PDF

选中图片后右键，选择合并 PDF。EdgeShelf 会按侧栏从上到下的顺序，在本机生成每张图片一页的 PDF。保存后 PDF 自动加入侧栏，可直接拖入支持 PDF 的 AI 对话或其他软件。

这个流程适合把多张截图整理成一个附件。生成的是图片 PDF，不进行 OCR 或压缩。平台能否理解其中的图片，以及文件大小、页数和上传数量限制，取决于平台自身的支持情况。

### 下载与使用

- 支持 Windows 10 / 11 x64，界面可切换中文和 English。
- 提供便携 ZIP 和单文件 EXE，两种方式都无需另装 .NET。
- 从 [最新发布页](https://github.com/dhmingzi358746-create/EdgeShelf/releases/latest) 下载。ZIP 解压后运行 `EdgeShelf.exe`，或直接运行单文件 EXE。
- 应用本身不上传截图或文件内容，也无需账号。将文件交给其他软件后的处理由接收软件负责。
- 自动收纳的截图默认保留 24 小时，可在托盘菜单调整保留时间，也可右键固定。重要图片请另存备份。

项目仍在迭代，多显示器、不同缩放比例和软件拖放兼容性需要更多反馈。欢迎通过 [Issues](https://github.com/dhmingzi358746-create/EdgeShelf/issues) 提交使用问题和建议。如果这个工具对你有帮助，欢迎在仓库点 Star 支持后续更新。

**EdgeShelf 源码公开，采用 [PolyForm Noncommercial 1.0.0](../LICENSE.md)，使用须符合该许可证允许的非商业用途。第三方组件保留各自许可，详见 [NOTICE](../NOTICE)。**

[GitHub 项目](https://github.com/dhmingzi358746-create/EdgeShelf) · [下载最新版](https://github.com/dhmingzi358746-create/EdgeShelf/releases/latest)
