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

## 發佈常駐版本

日常使用的版本發佈到專案外的資料夾，開發建置時就不會被鎖檔。更新前請先從系統匣「結束」程式。

```
dotnet publish HalfWidthGuard.csproj -c Release -o ../HalfWidthGuard_App
```

開機啟動：在 `shell:startup` 放一個指向 `HalfWidthGuard_App\HalfWidthGuard.exe` 的捷徑。
