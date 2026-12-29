# 找陌生人試玩

## 匿名過關紀錄

- 程式在 `unity/Assets/Scripts/App/Diary.cs`。收件位置寫在 `unity/Assets/Resources/diary.txt`。檔案裡沒有網址時，遊戲不會記錄或送出任何東西。
- 記的東西：開始、重來、被撞、過關、離開、跳過、提示、卡死、提示用完、拆禮物；加上關卡、步數、秒數、復原次數、剩幾個提示、App 版本，和手機自己產生的亂數。沒有名字、帳號、裝置識別碼或位置。
- 沒網路時留在手機，下次再送，最多 500 筆。同一筆可能送到兩次，報表用 `id` 去掉重複。
- 開過「打開全部關卡」的人不列入報表。
- 在電腦上完整試玩時已確認能送達；真的手機和真的收件位置還沒試過。

### 收件位置（2026 年 12 月 30 日設好，使用者同意）

- Supabase 專案 `road-survival`（免費方案，首爾），和使用者的其他 App 分開。資料表由 `game/tools/diary.sql` 建立。
- `diary.txt` 裡是公開金鑰（publishable），本來就可以放在 App 裡。實測過：能新增；讀、改、亂填事件、假造時間都會被拒絕。**secret 金鑰不要放進專案。**
- 免費專案一個星期沒人用會暫停；玩家照樣能玩，紀錄留在手機，恢復後再送。
- 電腦上測試真的收件位置：`ROAD_DIARY=file ROAD_DIARY_TEST=1 game/tools/unity-tour.sh <資料夾>`。這種紀錄會標成測試手機，報表不算。

### 測試按鈕

「設定」裡的測試按鈕平常看不到。在最下面的版本號碼連點 7 下會出現，再點 7 下藏起來。打開過的手機算測試手機，不列入報表（`Save.Data.tester`）。

### 看結果

從 Supabase 把 `diary` 表匯出成 CSV，再跑 `node game/tools/diary-report.js <檔案>`。測試：先開 `node game/tools/diary-report.js --listen <檔案.jsonl>`，再跑 `ROAD_DIARY=http://127.0.0.1:8131/ ROAD_DIARY_TEST=1 game/tools/unity-tour.sh <資料夾>`。

## 短影片

`ROAD_FILM=1 game/tools/unity-tour.sh <資料夾>`，再 `python3 game/tools/film.py <資料夾> promo/road-short.mp4`。素材約 400 MB，用完要清。貼文草稿在 `promo/posts.md`。

## 送審前要做的（等使用者同意）

- 真的手機上試一次，確認紀錄有送到。
- 確認下面的說明文字，再上傳新版本送外部測試審核。

### 給 Apple 和試玩者看的文字（草稿）

**測試版說明**：小鴨要平安過馬路回家。你走一步，車子才走一步，沒有時間限制。共 40 關加 6 關大師關，每 5 關有一份禮物。

**請幫忙測什麼**：從第一關開始玩，玩到不想玩為止。哪一關卡住、哪裡看不懂，請用 TestFlight 截圖回報。「提示」用完時看到的購買按鈕只是示意，不會收費。

**審核備註**：不需要登入。沒有真的付費。
