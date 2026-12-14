# [BUG] `[BindableProperty]` generator silently skips XAML code-behind classes whose base type comes from the XAML source generator (18.0.0 regression)

## Is there an existing issue for this?

- [x] I have searched the existing issues

## Did you read the "Reporting a bug" section on Contributing file?

- [x] I have read the "Reporting a bug" section on Contributing file: https://github.com/CommunityToolkit/Maui/blob/main/CONTRIBUTING.md#reporting-a-bug

## Current Behavior

A `[BindableProperty]` partial property declared in a XAML code-behind class that has **no base type in its own declaration** is skipped by the 18.0.0 generator, and the build fails with `CS0117` on the missing `{PropertyName}Property` field, with **no toolkit diagnostic explaining why**.

```csharp
// Controls/BuggyControl.xaml.cs
// The base type (ContentView) is declared by MAUI's XAML source generator, not here.
public partial class BuggyControl
{
    [BindableProperty]
    public partial string Caption { get; set; }

    public BuggyControl()
    {
        InitializeComponent();
    }
}
```

```xml
<!-- Controls/BuggyControl.xaml -->
<ContentView x:Class="MauiAppMctBindablePropertyXamlCodeBehind.Controls.BuggyControl">
    <Label Text="{Binding Caption}" />
</ContentView>
```

```xml
<!-- Controls/Consumer.xaml -->
<ContentView x:Class="MauiAppMctBindablePropertyXamlCodeBehind.Controls.Consumer"
             xmlns:controls="clr-namespace:MauiAppMctBindablePropertyXamlCodeBehind.Controls">
    <controls:BuggyControl Caption="hello" />
</ContentView>
```

Build result:

```
Controls/Consumer.xaml(4,96): error CS0117: 'BuggyControl' does not contain a definition for 'CaptionProperty'
```

The generated file contains a stub instead of the implementation:

```csharp
// obj/gen/CommunityToolkit.Maui.SourceGenerators/.../MauiAppMctBindablePropertyXamlCodeBehind.Controls.BuggyControl.g.cs
public partial class BuggyControl
{
    public partial string Caption { get => throw null!; set => throw null!; }
}
```

No `MCTSGxxx` diagnostic is reported, so the `CS0117` is the only clue.

The same project builds without any change on **CommunityToolkit.Maui 17.0.0** (with `MCTEXP001` suppressed), and the 17.0.0 generator emits the expected `CaptionProperty` field and property body.

## Expected Behavior

Either:

1. the property is generated as in 17.0.0, or
2. at minimum, a diagnostic (`MCTSG037` or a dedicated one) is reported on the property so the failure is understandable and has a documented workaround.

## Steps To Reproduce

1. Clone the repro repository linked below.
2. `dotnet build MauiAppMctBindablePropertyXamlCodeBehind.csproj` → `CS0117: 'BuggyControl' does not contain a definition for 'CaptionProperty'`.
3. Switch `CommunityToolkit.Maui` to 17.0.0 + add `<NoWarn>MCTEXP001</NoWarn>` → build succeeds.

Minimal `.csproj` used:

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net11.0</TargetFramework>
    <UseMaui>true</UseMaui>
    <Nullable>enable</Nullable>
    <LangVersion>15.0</LangVersion>
    <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
    <CompilerGeneratedFilesOutputPath>$(BaseIntermediateOutputPath)gen</CompilerGeneratedFilesOutputPath>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Microsoft.Maui.Controls" Version="11.0.20" />
    <PackageReference Include="CommunityToolkit.Maui" Version="18.0.0" />
  </ItemGroup>
</Project>
```

## Link to public reproduction project repository

https://github.com/tranb3r/Issues/tree/main/MauiAppMctBindablePropertyXamlCodeBehind

## Environment

- .NET MAUI CommunityToolkit: 18.0.0 (regression; works on 17.0.0)
- OS: Windows 11 Pro (10.0.26300.0)
- .NET MAUI: 11.0.20 (`Microsoft.Maui.Controls`), .NET SDK 11.0.101
- MAUI workload 11.0.0/11.0.100

## Anything else?

### Root cause (my analysis)

In 18.0.0 (PR #3461), `BindablePropertyRules.GetBlockingDiagnostic` now calls `DerivesFromBindableObject(propertySymbol.ContainingType)`, which walks `INamedTypeSymbol.BaseType`:

```csharp
static bool DerivesFromBindableObject(INamedTypeSymbol host)
{
    for (var current = host; current is not null; current = current.BaseType)
    {
        if (current.TypeKind is TypeKind.Error || SymbolMatching.IsNamedType(current, "Microsoft.Maui.Controls.BindableObject"))
        {
            return true;
        }
    }

    return false;
}
```

When the base type is declared by MAUI's XAML source generator (the usual `x:Class` setup where the code-behind class has no base list), the toolkit generator **cannot see that generated partial declaration**. It sees `BuggyControl : object`, so the check fails, the property is skipped, and `SkippedPropertyStubs.TryCreate` writes the `throw null!` stub.

The analyzer, in contrast, runs after the generators, sees the merged class (`BuggyControl : ContentView`), so it does not report `MCTSG037`. That mismatch is why the build fails with no toolkit diagnostic — the stub exists precisely so that the "explains the skip" diagnostic can be reported, but here the diagnostic is invisible because of generator/analyzer visibility asymmetry.

### Notes

- Adding the base type to the code-behind fixes it (`public partial class BuggyControl : ContentView`), which is what we are using as a workaround. It matches the class declaration emitted by the XAML source generator.
- This is silent and affects every XAML control in an app that uses `[BindableProperty]` and relies on the XAML root element for its base type, so a fix or at least a diagnostic would be valuable.
- Related: dotnet/maui#40759 (XAML source generator cannot see members written by another source generator). That issue explains why generated `{PropertyName}Property` fields are invisible to XAML source generation, but not why this generator skips the property altogether.


