# План перетворення «Insait Edit ImageCreator» на AXAML-генератор іконок (MINIMAL)

> Документ для **Claude Opus 4.6** та **Claude Sonnet 4.6**.
> Ціль — мінімальна переробка: **жодних нових .cs-файлів**, тільки нові **.axaml** + правки існуючих.

---

## 0. TL;DR

1. Викинути підтримку solution/csproj/MSIX/publish/run-debug/термінала/NuGet-менеджера.
2. Замість теперішнього поняття «проект» ввести **Image Project** — просто один `.axaml` файл з Avalonia-елементами (без .csproj, без солюшена).
3. У головному вікні: **редактор AXAML + кнопка ▶ Run** → відкривається прев'ю + кнопка **🖼 Render PNG** → зберігає одну PNG-іконку поряд з `.axaml`.
4. Зберегти: AXAML-рендер-движок, Roslyn/AXAML IntelliSense, діагностику, GitHub-дешборд, FileTree, редактор коду.
5. **Обмеження:** нові **.cs** файли створювати ЗАБОРОНЕНО. Нова логіка — або в існуючих .cs (partial-класах), або через нові **.axaml**, прив'язані до вже існуючих класів.

---

## 1. Робочий простір

- Коренева папка: `D:\Insait-Edit-Imagecreator\Insait Edit ImageCreator`
- Таргет: **.NET 10**, **Avalonia 11**, C# 12+
- Проект-файл: `Insait Edit ImageCreator.csproj`
- Гілка: `feature/icon-generator` від `main`

**Заборонено чіпати (тільки розширювати через partial):**
- `MainWindow.FileTree.cs`
- `AxamlLiveHost.axaml(.cs)` — движок AXAML (додавати публічні методи в partial-класі, існуюче не ламати).
- Roslyn-стек: `Services/Roslyn*`, `CodeAnalysisService`, `AxamlCompletionEngine`, `CSharpCompletionService`, `QuickFixService`, `InlineDiagnosticService`.
- `Controls/Roslyn*`, `Controls/Diagnostic*`.
- `Insait Code Editor/*`.

---

## 2. Інвентаризація

### 2.1 ЗАЛИШИТИ
AXAML-движок (`AxamlLiveHost`, `AxamlPreviewWindow`, `PreviewErrorWindow`), FileTree, редактор коду, Roslyn-UI/сервіси, діагностика, `ImageViewerWindow`, GitHub-інфраструктура (`GitHubAccountService`, `GitHubOAuthService`, `GitHubTokenDbService`, `GitService`, `GitDetectionService`, `GitWindow`, `GitPanelControl`, `CloneRepositoryWindow`), `NotificationsWindow`, `MenuWindow`, `WelcomeWindow`, `UserAgreementWindow`, `RecentProjectsWindow`/`RecentProjectsService`, `EncodingWindow`, `FileService`, `FileTemplateService`, `NotificationService`, `LocalizationService`, `SettingsDbService`, `BuildService` (адаптувати), `ViewModels/MainViewModel` (урізати), `App.axaml(.cs)`, `Program.cs`.

### 2.2 ВИДАЛИТИ
- `NewSolutionWindow`, `SolutionPropertiesWindow`, `SelectProjectWindow`, `AddProjectToSolutionWindow`.
- `NewProjectWindow`, `ProjectPropertiesWindow`, `AddNewItemWindow`, `Controls/ProjectProps/*`.
- `PublishWindow`, `PublishProgressWindow`, `MsixManagerWindow`.
- `RunConfigurationsWindow`, `CompoundRunWindow`, `AutoFixWindow`.
- `Terminal/*`, `Controls/TerminalControl.cs`, `Controls/ConPtyHost.cs`, `Controls/AnsiGridTerminalControl.cs`, `Controls/AnsiGridBuffer.cs`, `Controls/AnsiParser.cs`, `Services/TerminalSessionManager`.
- `Controls/NuGetPanelControl`, `Services/NuGetService`, `Services/NuGetReferenceResolver`.
- `Services/SolutionService`, `PublishService`, `MsixService`, `DebugService`, `RunConfigurationService`, `ShellIconService`, `CopilotCliService*`, `GitHubCopilotService`, `ProjectCreationGitService`.
- `setstandard/`, `artifacts/`.
- У `.csproj`: ItemGroup для `React Ui\dist\**`.
- NuGet: `Microsoft.Build*`, `Microsoft.CodeAnalysis.Workspaces.MSBuild`, `Microsoft.TemplateEngine.*`, `NuGet.Protocol`, `Tmds.DBus.Protocol`.

### 2.3 МОДИФІКУВАТИ (тільки існуючі .cs + нові .axaml)
| Файл | Що робимо |
|---|---|
| `MainWindow.axaml` | Прибрати меню Solution/Publish/Run/Debug/Terminal/NuGet. Додати кнопки **▶ Run** та **🖼 Render PNG** у toolbar. Зліва — FileTree (не чіпати). Центр — редактор AXAML (існуючий). Справа — прев'ю через `AxamlLiveHost`. |
| `MainWindow.cs` / `MainWindow.Methods.cs` | Додати хендлери `OnRunClicked`, `OnRenderPngClicked`. Викликати `AxamlLiveHost.LoadAxaml(text)` та `RenderTargetBitmap.Save(path)`. Нові методи — **у вже існуючих partial-класах**, без нових .cs. |
| `ViewModels/MainViewModel.cs` | Видалити solution/project/run/debug-поля. Додати: `CurrentAxamlPath`, `CanRender`, `CanvasWidth`, `CanvasHeight`. |
| `AxamlLiveHost.axaml.cs` | **Додати** (в тому ж partial-класі): `Visual? GetRootVisual()`, `Task<RenderTargetBitmap> RenderToBitmapAsync(PixelSize size, Vector dpi)`. Нічого існуючого не ламати. |
| `MenuWindow.axaml` | Прибрати IDE-пункти, лишити File/Edit/View/GitHub/Help. |
| `WelcomeWindow.axaml(.cs)` | «New Image» (створює новий `.axaml` з шаблоном), «Open Image» (`.axaml`), «Clone from GitHub», «Recent». |
| `RecentProjectsService.cs` | Зберігати шляхи до `.axaml`-файлів. |
| `GitWindow.axaml` / `GitPanelControl.*` | Залишити як GitHub-дешборд (косметично). |
| `Services/BuildService.cs` | Переозначити «білд» = `AvaloniaRuntimeXamlLoader.Load(currentAxaml)` + Roslyn-діагностика → `DiagnosticsPanel`. Жодного `Microsoft.Build`. |
| `App.axaml.cs` | Прибрати DI-реєстрації видалених сервісів. |
| `Insait Edit ImageCreator.csproj` | Видалити PackageReference (§2.2) + `React Ui\dist\**` ItemGroup. **Нічого не додавати** — PNG робимо через `RenderTargetBitmap.Save`, Git залишається як є. |

---

## 3. Нова доменна модель

**Немає окремих класів.** Image Project = один `.axaml` файл з Avalonia-елементами. PNG зберігається поруч із тим же ім'ям (`MyIcon.axaml` → `MyIcon.png`).

Шаблон нового `.axaml` (вшити константою в існуючий `FileTemplateService`):
```xml
<Border xmlns="https://github.com/avaloniaui"
        Width="512" Height="512" Background="Transparent">
  <!-- Склади іконку з Avalonia-елементів -->
  <Grid>
    <Ellipse Width="400" Height="400" Fill="#3B82F6"/>
    <TextBlock Text="A" FontSize="240" FontWeight="Bold" Foreground="White"
               HorizontalAlignment="Center" VerticalAlignment="Center"/>
  </Grid>
</Border>
```

---

## 4. Нові .axaml файли (ЄДИНЕ, що можна створювати)

Правило: **кожен новий `.axaml` не повинен вимагати нового `.cs`.**
Варіанти:
- **A.** `x:Class` вказує на **вже існуючий** клас (наприклад, `NewImageWindow.axaml` → `x:Class="InsaitEditImageCreator.WelcomeWindow"` — ні; правильно: новий AXAML прив'язаний до існуючого наявного вікна-обгортки).
- **B.** AXAML без `x:Class`; відкривається через `new Window { Content = (Control)AvaloniaXamlLoader.Load(stream) }` з існуючих методів.

### 4.1 `Controls/NewImageWindow.axaml` (варіант B — без code-behind)
- Поля: Name, Folder, Canvas size (64/128/256/512/1024/custom).
- Завантажується через `AvaloniaXamlLoader.Load` з існуючого `WelcomeWindow.axaml.cs` / `MainWindow.Methods.cs`.
- Створює `.axaml` з шаблоном §3 через `File.WriteAllText` (існуючий `FileService`).

### 4.2 `Controls/RenderShowcaseWindow.axaml` (опційно, варіант B)
- Анімований показ процесу рендеру.
- Код — у `MainWindow.Methods.cs` або `AxamlPreviewWindow.axaml.cs`.

> Якщо підхід B неможливий для конкретного діалогу — **зупинитись і спитати користувача**, а не створювати новий `.cs`.

---

## 5. UI-зміни

### 5.1 `MainWindow.axaml` — розкладка
```
┌─────────────────────────────────────────────────────────────┐
│ Menu: File | Edit | View | GitHub | Help                    │
│ Toolbar: [▶ Run]  [🖼 Render PNG]  [💾 Save]  [GitHub ▾]     │
├──────────┬────────────────────────────┬─────────────────────┤
│ FileTree │ Code Editor (existing)     │ Live Preview        │
│ (не      │  — редагує .axaml          │ (AxamlLiveHost)     │
│ чіпати)  │                            │                     │
├──────────┴────────────────────────────┴─────────────────────┤
│ DiagnosticsPanel (існуючий)                                 │
└─────────────────────────────────────────────────────────────┘
```

### 5.2 Кнопка **▶ Run**
Хендлер у `MainWindow.Methods.cs`:
1. Взяти текст з редактора.
2. Викликати `axamlLiveHost.LoadAxaml(text)` (існуючий API).
3. Помилки → `PreviewErrorWindow` / `DiagnosticsPanel`.

### 5.3 Кнопка **🖼 Render PNG**
Хендлер у `MainWindow.Methods.cs`:
1. `var bmp = await axamlLiveHost.RenderToBitmapAsync(new PixelSize(W, H), new Vector(96, 96))`.
2. `using var fs = File.Create(Path.ChangeExtension(currentAxamlPath, ".png")); bmp.Save(fs);`
3. Показати `ImageViewerWindow` з результатом.
4. Нотифікація через `NotificationService`.

### 5.4 `WelcomeWindow`
- «New Image» → `NewImageWindow.axaml` (завантажується без code-behind).
- «Open Image» → file picker `.axaml`.
- «Recent» → `RecentProjectsService`.
- «GitHub» → існуючий `GitWindow`.

---

## 6. NuGet залежності

**Видалити:** `Microsoft.Build*`, `Microsoft.CodeAnalysis.Workspaces.MSBuild`, `Microsoft.TemplateEngine.*`, `NuGet.Protocol`, `Tmds.DBus.Protocol`.

**Нічого не додаємо.** PNG — через Avalonia `RenderTargetBitmap.Save(stream)`. Git — існуючий стек.

**Залишити:** `Avalonia.*`, `Octokit`, `LiteDB`, `Microsoft.CodeAnalysis.*` (крім Workspaces.MSBuild), `System.Drawing.Common`.

---

## 7. Roadmap

> Кожен етап — компіляція без помилок + коміт `stage-N: <опис>`.

### Етап 0 — підготовка
- [ ] Гілка `feature/icon-generator` від `main`.

### Етап 1 — чистка
- [ ] Видалити файли §2.2.
- [ ] Прибрати DI-реєстрації у `App.axaml.cs`.
- [ ] Прибрати меню/кнопки у `MainWindow.axaml`, що тягнуть видалене.
- [ ] Почистити `.csproj`.
- [ ] `dotnet build` зелений.

### Етап 2 — Image Project замість проектів
- [ ] `WelcomeWindow.axaml(.cs)` — пункти New/Open Image.
- [ ] `NewImageWindow.axaml` (новий .axaml, БЕЗ code-behind; логіка у `WelcomeWindow.axaml.cs`).
- [ ] Шаблон `.axaml` з §3 вшити у `FileTemplateService`.
- [ ] `RecentProjectsService` → `.axaml`-шляхи.

### Етап 3 — Run + Render PNG (ключовий)
- [ ] Toolbar-кнопки **▶ Run** і **🖼 Render PNG** у `MainWindow.axaml`.
- [ ] Хендлери у `MainWindow.Methods.cs`.
- [ ] Розширити `AxamlLiveHost.axaml.cs` методом `RenderToBitmapAsync` (partial, без ламання існуючого).
- [ ] PNG поруч з `.axaml`, відкривається в `ImageViewerWindow`.

### Етап 4 — BuildService-адаптація
- [ ] Переписати `BuildService.cs` на `AvaloniaRuntimeXamlLoader.Load` + Roslyn-діагностику → `DiagnosticsPanel`.

### Етап 5 — GitHub dashboard (косметика)
- [ ] Перевірити `GitWindow`/`GitPanelControl` на посилання на видалені сервіси.

### Етап 6 (опційно) — `RenderShowcaseWindow.axaml`
- [ ] Тільки якщо з'явиться запит. Без нового `.cs`.

---

## 8. Ризики

| Ризик | Мітигація |
|---|---|
| `RenderTargetBitmap` тільки на UI thread | `Dispatcher.UIThread.InvokeAsync` |
| AXAML з `x:Class` не вантажиться | Реюзати sanitizer з `AxamlLiveHost` |
| Великі canvas (>4K) | Ліміт 4096×4096 у валідації |
| FileTree тримає посилання на видалене | Перед видаленням — `grep_search` по іменах |
| Вимога «жодних нових .cs» | AXAML без `x:Class` + `AvaloniaXamlLoader.Load` з існуючого класу |

---

## 9. Перевірка

```powershell
cd "D:\Insait-Edit-Imagecreator\Insait Edit ImageCreator"
dotnet build "Insait Edit ImageCreator.csproj" -c Debug
dotnet run   --project "Insait Edit ImageCreator.csproj" -c Debug
```

---

## 10. Правила для Claude

1. **НЕ створювати нові `.cs` файли.** Нова логіка — у вже існуючих partial-класах.
2. Нові `.axaml` — дозволено, але: або `x:Class` на існуючий клас, або без `x:Class` + `AvaloniaXamlLoader.Load`.
3. Не чіпати §2.1 «не чіпати» — лише partial-розширення.
4. Один етап — один коміт `stage-N: <опис>`.
5. Перед видаленням — `grep_search` по імені.
6. Після правок — `get_errors` на змінених файлах.
7. 3 невдалі спроби — стоп, питати користувача.
8. C# 12, file-scoped namespaces, nullable enabled. UI-рядки — `LocalizationService` (`en`, `uk`).

---

## 11. Артефакти

- Редактор `.axaml`-іконок: **Run + Render PNG** в одному вікні.
- Одна PNG на кнопку, поряд із `.axaml`.
- GitHub-дешборд (косметично).
- Діагностика через існуючий Roslyn/AXAML-стек.

**Старт з Етапу 0.**

