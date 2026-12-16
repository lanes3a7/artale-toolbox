# Artale 小工具箱

Windows 上的遊戲輔助小工具集合（.NET 8 WinForms）。版本紀錄見 [CHANGELOG.md](CHANGELOG.md)。遊戲機制筆記（攻擊力來源、表攻公式、防禦、命中）見 [docs/artale-mechanics.md](docs/artale-mechanics.md)，待實測項目見 [TODO.md](TODO.md)。

## 建置單一執行檔

```
dotnet publish ArtaleToolbox -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -o release
```

產出 `release/ArtaleToolbox.exe`，對方電腦不需安裝 .NET 即可執行。
