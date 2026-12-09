# HalfWidthGuard（半形守護）

輕量級 Windows 常駐工具，防止微軟注音因鍵盤誤觸而切換至全形輸入模式。

A lightweight Windows utility to prevent accidental full-width input mode switching in Microsoft Bopomofo.

## 功能

- 攔截 `Shift + Space`（全形／半形切換快速鍵）。
- 系統匣圖示按右鍵選單：開啟防護（取消勾選即暫停）、快捷鍵說明、結束。

## 限制

- 攔截為全域性：防護啟用時，所有程式都收不到 `Shift + Space`，按住 Shift 時按空白鍵也不會輸入空格。
- 以系統管理員身分執行的視窗在前景時無法攔截，除非本程式也以系統管理員身分執行。
- 不會把已經處於全形的模式切回半形。

## 建置

需要 .NET 10 SDK。

```
dotnet build HalfWidthGuard.sln -c Release
```

執行檔位於 `bin/Release/net10.0-windows/HalfWidthGuard.exe`。
