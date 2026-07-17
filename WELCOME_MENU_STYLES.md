# WelcomeWindow + MenuWindow — стилі для експорту в інші додатки

> Опис стилів і компонування вікон Welcome та Menu.
> IDE-специфічні елементи видалено. Код бехайнд не включено — він уже є.

---

## 1. Кольорова палітра

```
BgPrimary        #FF1F1A24  (темно-фіолетовий фон)
BgSecondary      #FF251D2E  (темно-пурпурний фон)  
BgTertiary       #FF352840  (пурпурний)
BorderColor      #FF3E3050  (фіолетовий)
TextPrimary      #FFF0E8F4  (світлий)
TextSecondary    #FF9E90B0  (сіро-фіолетовий)
TextMuted        #FF736886  (тьмяний)
AccentOrange     #FFFFC09F  (помаранчевий акцент)
AccentPurple     #FFDCC4FF  (пурпурний акцент)
AccentBlue       #FF89B4FA  (синій)
AccentGreen      #FFA6E3A1  (зелений)
```

Усі кольори мають відповідні Brush-ключі (напр. `BgPrimaryBrush`, `AccentOrangeBrush`).

---

## 2. Градієнти

**LeftPanelGradient** — ліва панель Welcome:
```
StartPoint="0,0" EndPoint="1,1"
  #FF2A1E38 @ 0
  #FF1D1828 @ 0.6
  #FF1A1520 @ 1
```

**AccentLineGradient** — вертикальна смужка зліва (3px):
```
StartPoint="0,0" EndPoint="0,1"
  #FFFFC09F @ 0
  #FFDCC4FF  @ 0.5
  Transparent @ 1
```

---

## 3. Стилі кнопок

### 3.1. `.window-control`
```xml
<Style Selector="Button.window-control">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{StaticResource TextSecondaryBrush}"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Width" Value="46"/>
    <Setter Property="Height" Value="32"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="HorizontalContentAlignment" Value="Center"/>
    <Setter Property="VerticalContentAlignment" Value="Center"/>
</Style>
<Style Selector="Button.window-control:pointerover">
    <Setter Property="Background" Value="#25FFFFFF"/>
</Style>
<Style Selector="Button.window-control.close:pointerover">
    <Setter Property="Background" Value="#CCE81123"/>
</Style>
```

### 3.2. `.action-btn` (Welcome)
```xml
<Style Selector="Button.action-btn">
    <Setter Property="Background" Value="#18FFFFFF"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="BorderBrush" Value="#30FFFFFF"/>
    <Setter Property="CornerRadius" Value="10"/>
    <Setter Property="Padding" Value="14,11"/>
    <Setter Property="HorizontalContentAlignment" Value="Left"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
<Style Selector="Button.action-btn:pointerover">
    <Setter Property="Background" Value="#28FFFFFF"/>
    <Setter Property="BorderBrush" Value="{StaticResource AccentOrangeBrush}"/>
</Style>
```

### 3.3. `.project-item` (список документів)
```xml
<Style Selector="Button.project-item">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="BorderBrush" Value="Transparent"/>
    <Setter Property="Padding" Value="12,10"/>
    <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
    <Setter Property="CornerRadius" Value="8"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
<Style Selector="Button.project-item:pointerover">
    <Setter Property="Background" Value="#12FFFFFF"/>
    <Setter Property="BorderBrush" Value="#30FFC09F"/>
</Style>
```

### 3.4. `.link-btn` (посилання)
```xml
<Style Selector="Button.link-btn">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{StaticResource AccentPurpleBrush}"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Padding" Value="0"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
<Style Selector="Button.link-btn:pointerover">
    <Setter Property="Foreground" Value="{StaticResource AccentOrangeBrush}"/>
</Style>
```

---

## 4. Стиль TextBox (пошук)

### `.search-box` (темний)
```xml
<Style Selector="TextBox.search-box">
    <Setter Property="Background" Value="#FF2A2035"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
    <Setter Property="BorderBrush" Value="{StaticResource BorderBrush}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="CornerRadius" Value="8"/>
    <Setter Property="Padding" Value="10,9"/>
    <Setter Property="FontSize" Value="13"/>
    <Setter Property="SelectionBrush" Value="#50DCC4FF"/>
    <Setter Property="CaretBrush" Value="{StaticResource AccentPurpleBrush}"/>
</Style>
<Style Selector="TextBox.search-box:focus">
    <Setter Property="BorderBrush" Value="{StaticResource AccentOrangeBrush}"/>
</Style>
<Style Selector="TextBox.search-box /template/ TextBlock#PART_Watermark">
    <Setter Property="Foreground" Value="#FF9E90B0"/>
    <Setter Property="Opacity" Value="1"/>
</Style>
```

---

## 5. Структура WelcomeWindow

```
┌─────────────────────────────────────────────────────┐
│  TitleBar (#3C3C3C, 40px)        [—] [✕]          │
├──────────────────┬──────────────────────────────────┤
│  LEFT PANEL 310px│  RIGHT PANEL *                   │
│  LeftPanelGradient│  Header: 🕐 Recent Documents  [🗑️]│
│  ┃ accent stripe │  Search: 🔍 Search...           │
│  ┃ (3px)         │  Documents list:                │
│                   │   ┌─────────────────────────┐   │
│  🖼️ Logo         │   │ 📄 Document name    2h │   │
│  Welcome to      │   │ C:\Docs\file.docx       │   │
│  Your App        │   └─────────────────────────┘   │
│  Document Editor │   ┌─────────────────────────┐   │
│  [v1.0.0]        │   │ 📄 Another doc   Yesterday│ │
│                   │   └─────────────────────────┘   │
│  [📄 New Doc]    │   Empty state: 📂 "No recent"  │
│  [📂 Open Doc]   │                                  │
│  [📋 New from    │                                  │
│    Template]     │                                  │
│                   │                                  │
│  ──────────       │                                  │
│  Help    About    │                                  │
└──────────────────┴──────────────────────────────────┘
```

**Зовнішній Border:** `BorderBrush="#FF4A3A5C" BorderThickness="1" CornerRadius="10" ClipToBounds="True"`

---

## 6. Структура MenuWindow (налаштування + мова)

> Категорій немає — обробка в головному вікні.
> MenuWindow містить тільки налаштування AI агента та перемикач мови.

```
┌─────────────────────────────────────────────────┐
│  TitleBar (#2D2438, 36px)   ⚙️ Settings    [✕] │
├─────────────────────────────────────────────────┤
│                                                 │
│  ─── AI Agent ───                               │
│                                                 │
│  🤖 External AI Agent Path:                     │
│  ┌─────────────────────────────────────┐        │
│  │ C:\Tools\ai-agent.exe           [📁]│        │
│  └─────────────────────────────────────┘        │
│                                                 │
│  ─── Language ───                               │
│                                                 │
│  🌐 Application Language:                        │
│  ┌─────────────────────────────────────┐        │
│  │ 🌍 English                     [▼]  │        │
│  └─────────────────────────────────────┘        │
│                                                 │
│  Available languages:                            │
│  [🇺🇸 English] [🇺🇦 Ukrainian] [🇩🇪 German]       │
│  [🇫🇷 French]   [🇪🇸 Spanish]   [🇹🇷 Turkish]     │
│                                                 │
│  ─────────────────────                           │
│              [✓ Save]     [✕ Cancel]            │
└─────────────────────────────────────────────────┘
```

**Зовнішній Border:** `BorderBrush="#FF3E3050" BorderThickness="1" CornerRadius="8"`

### Елементи MenuWindow

**TitleBar** — `#FF2D2438` з іконкою ⚙️ та текстом "Settings", кнопка ✕.

**Секція AI Agent:**
- Заголовок `─── AI Agent ───` з TextBlock, `FontSize="11" FontWeight="SemiBold" LetterSpacing="1.5"`
- Поле вводу шляху (TextBox з кнопкою 📁 для вибору файлу)
- Стиль TextBox — `.search-box` або `.dark`

**Секція Language:**
- Заголовок `─── Language ───`
- ComboBox з мовами (або ListBox з прапорцями)
- Ряд кнопок-прапорців для швидкого перемикання:
```xml
<Style Selector="Button.lang-btn">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="BorderBrush" Value="{StaticResource BorderBrush}"/>
    <Setter Property="CornerRadius" Value="8"/>
    <Setter Property="Padding" Value="12,8"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
</Style>
<Style Selector="Button.lang-btn:pointerover">
    <Setter Property="BorderBrush" Value="{StaticResource AccentOrangeBrush}"/>
    <Setter Property="Background" Value="#12FFFFFF"/>
</Style>
<Style Selector="Button.lang-btn.active">
    <Setter Property="BorderBrush" Value="{StaticResource AccentOrangeBrush}"/>
    <Setter Property="Background" Value="#28FFFFFF"/>
</Style>
```

**Кнопки внизу:** Save (`.primary-button`) + Cancel (`.action-btn` або `.link-btn`).

---

## 7. Тітлбар (обидва вікна)

```xml
<Grid RowDefinitions="36,*">
    <Grid Grid.Row="0" Background="#FF3C3C3C">
        <Grid ColumnDefinitions="*,Auto">
            <Panel Grid.Column="0" Background="Transparent"
                   PointerPressed="TitleBar_PointerPressed">
                <StackPanel Orientation="Horizontal" VerticalAlignment="Center"
                            Margin="14,0" Spacing="8">
                    <Image Source="avares://..." Width="18" Height="18"/>
                    <TextBlock Text="App Name" FontSize="12" FontWeight="SemiBold"
                               Foreground="{StaticResource AccentOrangeBrush}"/>
                    <TextBlock Text="—" Foreground="#FF555555"/>
                    <TextBlock Text="Welcome" Foreground="#FF888888"/>
                </StackPanel>
            </Panel>
            <StackPanel Grid.Column="1" Orientation="Horizontal">
                <Button Classes="window-control" Click="MinimizeButton_Click">
                    <Image Source="avares://.../MinButton.png" Width="26" Height="26"/>
                </Button>
                <Button Classes="window-control close" Click="CloseButton_Click">
                    <Image Source="avares://.../CloseButton.png" Width="26" Height="26"/>
                </Button>
            </StackPanel>
        </Grid>
    </Grid>
    ...
</Grid>
```

---

## 8. Що замінити для Word-подібного додатка

| WelcomeWindow              | Замінити на                    |
|----------------------------|--------------------------------|
| `Insait Edit ImageCreator` | Назва вашого додатка           |
| `AXAML Icon Generator`     | Document Editor / Text Editor  |
| `New Icon Project`         | New Blank Document             |
| `Create a new image project` | Create a new empty document   |
| `Open Icon Project`        | Open Document                  |
| `Open an existing .icnproj file` | Open an existing document |
| `Clone Repository`         | New from Template              |
| `Get icon project from Git` | Start from a predefined template |
| `Recent Icon Projects`     | Recent Documents               |
| `🔍 Search recent icon projects...` | 🔍 Search recent documents... |
| `Clear icon projects list` | Clear recent documents list    |
| `RecentProjectsList`       | RecentDocumentsList            |
| `ProjectType`              | FileType                       |
| `🎨` (іконка кнопки)       | `📄`                           |
| `⬇️` (клонувати)           | `📋`                           |

| MenuWindow                 | Замінити на                    |
|----------------------------|--------------------------------|
| 🖼️ Menu                   | ⚙️ Settings                   |
| Категорії + пункти        | AI Agent path + Language list  |

---

## 9. Локалізація (опціонально)

Усі текстові елементи мають `Name` для доступу з code-behind.
Можна використати `LocalizationService.Get()` як в оригіналі:

```csharp
Title = L("Welcome.Title");
WelcomeHeaderText.Text = L("Welcome.Header");
RecentDocsHeader.Text = L("Welcome.RecentDocs");
SearchBox.PlaceholderText = L("Welcome.SearchPlaceholder");
```
