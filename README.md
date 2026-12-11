# HalfWidthGuard（半形守護）

輕量級 Windows 常駐工具，防止微軟注音因鍵盤誤觸而切換至全形輸入模式。

A lightweight Windows utility to prevent accidental full-width input mode switching in Microsoft Bopomofo.

## 功能

- 攔截 `Shift + Space`（全形／半形切換快速鍵）。
- 每 0.5 秒檢查前景視窗的輸入法，若處於全形就自動切回半形（防護暫停時不處理）。
- 系統匣圖示按右鍵選單：開啟防護（取消勾選即暫停）、快捷鍵說明、結束。

## 限制

- 攔截為全域性：防護啟用時，所有程式都收不到 `Shift + Space`，按住 Shift 時按空白鍵也不會輸入空格。
- 以系統管理員身分執行的視窗在前景時無法攔截，除非本程式也以系統管理員身分執行。
- 自動切回半形靠對輸入法視窗送訊息，部分程式（如某些 UWP／現代化應用）可能不回應而無效。

## 建置

需要 .NET 10 SDK。

```
dotnet build HalfWidthGuard.sln -c Release
```

執行檔位於 `bin/Release/net10.0-windows/HalfWidthGuard.exe`。

## 發佈常駐版本

日常使用的版本發佈到專案外的資料夾，開發建置時就不會被鎖檔。

雙擊 `publish.cmd`：會自動關閉執行中的程式、發佈到 `..\HalfWidthGuard_App`，再重新啟動。產出為單一 `HalfWidthGuard.exe`（win-x64，需安裝 .NET 10 桌面執行環境）。

開機啟動：在 `shell:startup` 放一個指向 `HalfWidthGuard_App\HalfWidthGuard.exe` 的捷徑。

## 版本

系統匣圖示按右鍵，選單最上方會顯示目前版本，例如 `半形守護 v1.1.0+7168dec`：`1.1.0` 是版本號，`+` 後面是建置當下的 commit 前 7 碼。

- 版本號寫在 `HalfWidthGuard.csproj` 的 `<Version>`，改版時修改這一處。
- commit 碼只反映已提交的內容，所以發佈前請先 commit，才能用它確認常駐版本是否已更新。

## 發佈 Release

1. 修改 `HalfWidthGuard.csproj` 的 `<Version>`，commit 並 push。
2. 雙擊 `publish.cmd` 重新發佈，在系統匣選單確認版本與 commit 碼正確。
3. 在發佈用的那個 commit 打 tag 並推送：

   ```
   git tag -a v1.2.0 -m "v1.2.0"
   git push origin v1.2.0
   ```

4. 建立 Release 並附上執行檔：

   ```
   gh release create v1.2.0 ..\HalfWidthGuard_App\HalfWidthGuard.exe --title v1.2.0 --notes "變更說明"
   ```

   也可以在 GitHub 的 Releases 頁面按 **Draft a new release**，選既有 tag，再把 `HalfWidthGuard.exe` 拖進去。

tag 必須指向建置該執行檔的 commit，選單顯示的 commit 碼才會和 Release 對得上。
