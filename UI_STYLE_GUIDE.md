# Імпорт стилів вікон Welcome, Menu та інших елементів UI

> Цей документ описує багаторазові стилі, кольорову палітру та патерни компонування,
> які можна експортувати в інші Avalonia-додатки.
> Видалено елементи, притаманні тільки IDE (редактор коду, термінал, Git, Roslyn, тощо).

---

## 1. Кольорова палітра (Orange-Purple Dark Theme)

Усі вікна використовують спільну темну палітру:

| Призначення              | Колір        | HEX         | Brush Key              |
|--------------------------|--------------|-------------|------------------------|
| Фон головний             | Темно-фіолет. | `#FF1F1A24` | `BgPrimaryBrush`       |
| Фон поверхні             | Темно-пурпур. | `#FF2A2230` | `BgSecondaryBrush`     |
| Фон третинний            | Пурпурний    | `#FF352840` | `BgTertiaryBrush`      |
| Межі                     | Фіолетовий   | `#FF3E3050` | `BorderBrush`          |
| Текст основний           | Світлий      | `#FFF0E8F4` | `TextPrimaryBrush`     |
| Текст другорядний         | Сіро-фіолет. | `#FF9E90B0` | `TextSecondaryBrush`   |
| Текст приглушений         | Тьмяний      | `#FF736886` | `TextMutedBrush`       |
| Акцент помаранчевий      | Персиковий   | `#FFFFC09F` | `AccentOrangeBrush`    |
| Акцент пурпурний         | Світло-фіол. | `#FFDCC4FF` | `AccentPurpleBrush`    |
| Акцент синій             | Блакитний    | `#FF89B4FA` | `AccentBlueBrush`      |
| Акцент зелений           | Світло-зел.  | `#FFA6E3A1` | `AccentGreenBrush`     |
| Акцент червоний          | Рожевий      | `#FFF38BA8` | `AccentRedBrush`       |

**Тітлбар** — суцільний сірий `#FF3C3C3C` (ключ `TitleBarGradient` або `#FF2D2438` для меню).

---

## 2. Стилі кнопок

### 2.1. `Button.window-control`
Кнопки згортання/закриття в тітлбарі.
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
    <Setter Property="Background" Value="#CCE81123"/> <!-- червоний для Close -->
</Style>
```

### 2.2. `Button.action-btn`
Основні кнопки дій (Новий проєкт, Відкрити, тощо). Бувають двох варіантів:

**Welcome-стиль (напівпрозорий):**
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

**RecentProjects-стиль (суцільний):**
```xml
<Style Selector="Button.action-btn">
    <Setter Property="Background" Value="{StaticResource BgTertiaryBrush}"/>
    <Setter Property="Foreground" Value="{StaticResource TextPrimaryBrush}"/>
    <Setter Property="BorderThickness" Value="1"/>
    <Setter Property="BorderBrush" Value="{StaticResource BorderBrush}"/>
    <Setter Property="CornerRadius" Value="6"/>
    <Setter Property="Padding" Value="14,8"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
```

### 2.3. `Button.project-item`
Елементи списку недавніх проєктів.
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

### 2.4. `Button.link-btn`
Посилання (документація, GitHub, очищення списку).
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

### 2.5. `Button.menu-category` (MenuWindow)
Категорії в лівій панелі меню.
```xml
<Style Selector="Button.menu-category">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="#FFF0E8F4"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Padding" Value="16,10"/>
    <Setter Property="HorizontalAlignment" Value="Stretch"/>
    <Setter Property="HorizontalContentAlignment" Value="Left"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
<Style Selector="Button.menu-category:pointerover">
    <Setter Property="Background" Value="#20DCC4FF"/>
</Style>
<Style Selector="Button.menu-category.active">
    <Setter Property="Background" Value="#30FFC09F"/>
</Style>
```

### 2.6. `Button.menu-item` (MenuWindow)
Пункти в правій панелі меню.
```xml
<Style Selector="Button.menu-item">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Padding" Value="8,5"/>
    <Setter Property="HorizontalAlignment" Value="Stretch"/>
    <Setter Property="HorizontalContentAlignment" Value="Stretch"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
<Style Selector="Button.menu-item:pointerover">
    <Setter Property="Background" Value="#20DCC4FF"/>
</Style>
```

### 2.7. `Button.primary-button`
Акцентна кнопка (помаранчева).
```xml
<Style Selector="Button.primary-button">
    <Setter Property="Background" Value="{StaticResource AccentOrangeBrush}"/>
    <Setter Property="Foreground" Value="#FF1F1A24"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Padding" Value="16,10"/>
    <Setter Property="CornerRadius" Value="6"/>
    <Setter Property="FontWeight" Value="SemiBold"/>
    <Setter Property="Cursor" Value="Hand"/>
</Style>
```

### 2.8. `Button.icon-button`
Квадратна іконкова кнопка 36×36.
```xml
<Style Selector="Button.icon-button">
    <Setter Property="Width" Value="36"/>
    <Setter Property="Height" Value="36"/>
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="CornerRadius" Value="8"/>
    <Setter Property="Padding" Value="0"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="HorizontalContentAlignment" Value="Center"/>
    <Setter Property="VerticalContentAlignment" Value="Center"/>
</Style>
<Style Selector="Button.icon-button:pointerover">
    <Setter Property="Background" Value="#20FFDAB0"/>
</Style>
```

### 2.9. `Button.remove-btn`
Маленька кнопка видалення (×).
```xml
<Style Selector="Button.remove-btn">
    <Setter Property="Background" Value="Transparent"/>
    <Setter Property="Foreground" Value="{StaticResource TextMutedBrush}"/>
    <Setter Property="BorderThickness" Value="0"/>
    <Setter Property="Width" Value="22"/>
    <Setter Property="Height" Value="22"/>
    <Setter Property="Padding" Value="0"/>
    <Setter Property="CornerRadius" Value="4"/>
    <Setter Property="Cursor" Value="Hand"/>
    <Setter Property="IsVisible" Value="False"/>
</Style>
<Style Selector="Button.remove-btn:pointerover">
    <Setter Property="Background" Value="#30F38BA8"/>
    <Setter Property="Foreground" Value="{StaticResource AccentRedBrush}"/>
</Style>
```

---

## 3. Стилі текстових полів

### 3.1. `TextBox.search-box` (темний варіант)
Для пошуку на темному фоні.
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

### 3.2. Глобальний стиль `TextBox` (світлий фон)
```xml
<Style Selector="TextBox">
    <Setter Property="CaretBrush" Value="#FF6C2FA0"/>
    <Setter Property="Background" Value="#FFF7F2EC"/>
    <Setter Property="Foreground" Value="#FF1F1A24"/>
    <Setter Property="BorderBrush" Value="#FFB8A6C4"/>
    <Setter Property="SelectionBrush" Value="#66E9C9B8"/>
    <Setter Property="SelectionForegroundBrush" Value="#FF1F1A24"/>
</Style>
```

### 3.3. `TextBox.dark` (альтернативний темний фон)
```xml
<Style Selector="TextBox.dark">
    <Setter Property="Background" Value="#FF252030"/>
    <Setter Property="Foreground" Value="#FFF0E8F4"/>
    <Setter Property="BorderBrush" Value="#FF3E3050"/>
    <Setter Property="CaretBrush" Value="#FFFFC09F"/>
    <Setter Property="SelectionBrush" Value="#50FFC09F"/>
</Style>
```

---

## 4. Патерни компонування вікон

### 4.1. WelcomeWindow — Двоколонковий екран привітання

```
┌─────────────────────────────────────────────┐
│  Тітлбар (36px, #3C3C3C)  [—][✕]          │
├──────────────┬──────────────────────────────┤
│  Ліва панель  │  Права панель                │
│  310px        │  * (flex)                    │
│  Gradient bg  │  Заголовок "Recent Projects" │
│  + Accent     │  Пошук                       │
│  Stripe (3px) │  Список проєктів             │
│               │  Empty state                 │
│  Логотип      │                              │
│  Назва + верс.│                              │
│               │                              │
│  Кнопки дій   │                              │
│  (New/Open/   │                              │
│   Clone)      │                              │
│               │                              │
│  Footer:      │                              │
│  посилання    │                              │
└──────────────┴──────────────────────────────┘
```

**Ліва панель** — градієнт `LeftPanelGradient`:
```xml
<LinearGradientBrush x:Key="LeftPanelGradient" StartPoint="0,0" EndPoint="1,1">
    <GradientStop Color="#FF2A1E38" Offset="0"/>
    <GradientStop Color="#FF1D1828" Offset="0.6"/>
    <GradientStop Color="#FF1A1520" Offset="1"/>
</LinearGradientBrush>
```

**Акцентна смужка** зліва (3px):
```xml
<LinearGradientBrush x:Key="AccentLineGradient" StartPoint="0,0" EndPoint="0,1">
    <GradientStop Color="#FFFFC09F" Offset="0"/>
    <GradientStop Color="#FFDCC4FF" Offset="0.5"/>
    <GradientStop Color="Transparent" Offset="1"/>
</LinearGradientBrush>
```

### 4.2. MenuWindow — Двоколонкове меню

```
┌─────────────────────────────────────────────┐
│  Тітлбар (#2D2438)   [✕]                   │
├──────────┬──────────────────────────────────┤
│ 160px    │  * (flex)                        │
│ Категорії│  Пункти вибраної категорії        │
│          │                                   │
│ [Файл]   │  ▶ Новий проєкт                   │
│ [Правка] │  ▶ Відкрити                       │
│ [Вигляд] │  ▶ Зберегти                       │
│          │                                   │
└──────────┴──────────────────────────────────┘
```

### 4.3. RecentProjectsWindow — Список недавніх проєктів

```
┌─────────────────────────────────────────────┐
│  Тітлбар (36px, #3C3C3C)  [✕]              │
├─────────────────────────────────────────────┤
│  Пошук                          [Clear]     │
├─────────────────────────────────────────────┤
│  Recent projects                   (count)   │
├─────────────────────────────────────────────┤
│  ┌───────────────────────────────────────┐  │
│  │ 🎨 Icon Project           2 hours ago │  │
│  │ C:\Projects\icon.icnproj             │  │
│  ├───────────────────────────────────────┤  │
│  │ 📂 Logo Design           Yesterday   │  │
│  │ C:\Projects\logo.icnproj             │  │
│  └───────────────────────────────────────┘  │
├─────────────────────────────────────────────┤
│                    [📁 Open] [Close]         │
└─────────────────────────────────────────────┘
```

### 4.4. NotificationsWindow — Панель сповіщень

```
┌─────────────────────────────────────────────┐
│  🔔 Notification Center         [✕]        │
├─────────────────────────────────────────────┤
│  [Mark all read] [Clear all]   0 notif.     │
├─────────────────────────────────────────────┤
│  ┌───────────────────────────────────────┐  │
│  │ ⚠ ● Build complete     Build  12:30  │  │
│  │   Project "App" built successfully    │  │
│  └───────────────────────────────────────┘  │
├─────────────────────────────────────────────┤
│                                   [Close]   │
└─────────────────────────────────────────────┘
```

### 4.5. AboutWindow — Про додаток

```
┌─────────────────────────────────────┐
│  ℹ️ About App          [—][✕]      │
├─────────────────────────────────────┤
│  ⚡  App Name                       │
│      App subtitle                   │
│                                     │
│  Version 1.0.0                      │
│                                     │
│  Description text                   │
│                                     │
│  © 2026 App Name                    │
│                                     │
│            [ Close ]                │
└─────────────────────────────────────┘
```

---

## 5. Кастомний тітлбар (Window Chrome)

Усі вікна мають `WindowDecorations="None"` і власний тітлбар.

**Базова структура:**
```xml
<Grid RowDefinitions="36,*">
    <!-- Title bar -->
    <Grid Grid.Row="0" Background="#FF3C3C3C">
        <Grid ColumnDefinitions="*,Auto">
            <!-- Draggable area -->
            <Panel Grid.Column="0" Background="Transparent"
                   PointerPressed="TitleBar_PointerPressed">
                <StackPanel Orientation="Horizontal" VerticalAlignment="Center"
                            Margin="14,0" Spacing="8">
                    <Image Source="..." Width="18" Height="18"/>
                    <TextBlock Text="App Name" FontSize="12" FontWeight="SemiBold"
                               Foreground="{StaticResource AccentOrangeBrush}"/>
                </StackPanel>
            </Panel>
            <!-- Window controls -->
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
    <!-- Content -->
    <Grid Grid.Row="1">
        ...
    </Grid>
</Grid>
```

**Обробник перетягування:**
```csharp
private void TitleBar_PointerPressed(object? sender, PointerPressedEventArgs e)
{
    if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        BeginMoveDrag(e);
}
```

**Зовнішній Border** (обов'язково):
```xml
<Border BorderBrush="#FF3E3050" BorderThickness="1" CornerRadius="8" ClipToBounds="True">
    ...
</Border>
```

---

## 6. Градієнт логотипа

```xml
<Border Width="72" Height="72" CornerRadius="18">
    <Border.Background>
        <LinearGradientBrush StartPoint="0,0" EndPoint="1,1">
            <GradientStop Color="#FFFFC09F" Offset="0"/>
            <GradientStop Color="#FFFF8C42" Offset="1"/>
        </LinearGradientBrush>
    </Border.Background>
    <Image Source="..." Width="44" Height="44"
           HorizontalAlignment="Center" VerticalAlignment="Center"/>
</Border>
```

---

## 7. Робота з Emoji

Для коректного відображення кольорових емодзі:
```xml
<Style Selector="TextBlock.emoji">
    <Setter Property="FontFamily"
            Value="Segoe UI Emoji, Noto Color Emoji, Apple Color Emoji, Segoe UI Symbol"/>
</Style>
```

Або для всіх TextBlock всередині кнопок:
```xml
<Style Selector="Button TextBlock">
    <Setter Property="FontFamily" Value="Segoe UI Emoji, Segoe UI, Arial"/>
</Style>
```

---

## 8. Empty State (порожній список)

```xml
<StackPanel Name="EmptyState" IsVisible="False"
            HorizontalAlignment="Center" VerticalAlignment="Center" Spacing="4">
    <TextBlock Text="📂" FontSize="52" FontFamily="Segoe UI Emoji, Segoe UI"
               HorizontalAlignment="Center" Opacity="0.45"/>
    <TextBlock Text="No recent items" FontSize="15" FontWeight="SemiBold"
               Foreground="{StaticResource TextSecondaryBrush}"
               HorizontalAlignment="Center" Margin="0,12,0,4"/>
    <TextBlock Text="Create or open an item to get started" FontSize="12"
               Foreground="{StaticResource TextMutedBrush}"
               HorizontalAlignment="Center"/>
</StackPanel>
```

---

## 9. Іконки для кнопок (ресурси)

| Файл                    | Призначення          |
|-------------------------|----------------------|
| `MinButton.png`         | Згорнути             |
| `MaxButton.png`         | Розгорнути           |
| `CloseButton.png`       | Закрити              |
| `AppIcon (1).png`       | Іконка додатка       |

Всі іконки завантажуються через `avares://`.
Розмір: 26×26 для кнопок вікна, 18×18/20×20/44×72 для логотипа.

---

## 10. Шрифти

```xml
FontFamily="Segoe UI, Arial, Tahoma"
```

Для всього вікна задається через `Window.FontFamily`.
Для емодзі-тексту — `Segoe UI Emoji, Segoe UI, Arial`.
