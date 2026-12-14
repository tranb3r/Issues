# CommunityToolkit.Maui 18.0.0 — `[BindableProperty]` + XAML code-behind repro

Minimal repro for: `[BindableProperty]` is silently skipped (stub `get => throw null!;`) when the
partial class is a XAML code-behind that gets its base type from MAUI's XAML source generator.

## Run

```powershell
dotnet build MauiAppMctBindablePropertyXamlCodeBehind.csproj
```

Expected on CommunityToolkit.Maui **18.0.0**:

```
Controls/Consumer.xaml(4,96): error CS0117: 'BuggyControl' does not contain a definition for 'CaptionProperty'
```

No `MCTSGxxx` diagnostic is reported.

The generated file shows the stub:

```
obj/gen/CommunityToolkit.Maui.SourceGenerators/CommunityToolkit.Maui.SourceGenerators.BindablePropertyAttributeSourceGenerator/MauiAppMctBindablePropertyXamlCodeBehind.Controls.BuggyControl.g.cs
```

```csharp
public partial class BuggyControl
{
    public partial string Caption { get => throw null!; set => throw null!; }
}
```

## Workaround / proof

- Add the base type to the code-behind (`public partial class BuggyControl : ContentView`) → builds on 18.0.0.
- Or downgrade to CommunityToolkit.Maui 17.0.0 with `<NoWarn>MCTEXP001</NoWarn>` → builds, and the generated
  file contains the real `CaptionProperty` field and property body.
