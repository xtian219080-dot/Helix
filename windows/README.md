# Helix Windows x64 预览版

双击 Helix.exe。程序每次将内嵌网页写入 %LOCALAPPDATA%\Helix\Helix.html，使用标准安装路径下的 Edge 或 Chrome 独立窗口打开。不要直接编辑这个生成文件。数据存储在浏览器本地，换浏览器、换路径或清除浏览器数据可能导致原记录不可见。

从仓库根目录构建，Linux x64 需要 Node.js、Python 3、GCC、LLVM 19 共享库、librsvg 和支持 i386pep 的 GNU ld。

```sh
npm test
gcc -fshort-wchar windows/test.c -o /tmp/helix-test && /tmp/helix-test
python3 windows/build.py
```

输出为 windows/Helix.exe。模拟测试不覆盖实际 Windows 加载和浏览器行为。实机验证时请检查中文路径下的启动、创建桌面、关闭重开后的数据保留和网页资源打开。
