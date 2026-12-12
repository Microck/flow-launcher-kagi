#Requires -Version 7.5
$ErrorActionPreference = 'Stop'
Get-Command kagi.exe -CommandType Application | Out-Null
$ids = @{
    Quick = '8F22CABCD333454196FD23993EAFDD44'
    Translate = 'ECB44E1E4BF64B15BCAD136BC10943B6'
}
$d=Split-Path (Get-Process Flow.Launcher).Path
$refs=(Get-ChildItem "$PSHOME/ref/*.dll" -Exclude WindowsBase.dll).FullName
$refs+= 'Flow.Launcher','Flow.Launcher.Core','Flow.Launcher.Infrastructure','CommunityToolkit.Mvvm','Flow.Launcher.Plugin','PresentationCore','PresentationFramework','WindowsBase','System.Xaml','MdXaml','MdXaml.Plugins' | ForEach-Object {"$d\$_.dll"}

$metadata=[Microsoft.CodeAnalysis.MetadataReference[]]@($refs|ForEach-Object {[Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($_)})
$options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
foreach($kind in 'Translate','Quick'){
 $key=if($kind -eq 'Translate'){'kt'}else{'kq'}
 $dir="$env:APPDATA\FlowLauncher\Plugins\Kagi $kind"
 New-Item -ItemType Directory -Force $dir | Out-Null
 $dll="Kagi$kind.dll"
 $tree=[Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText((Get-Content "$PSScriptRoot\kagi-plugin.cs" -Raw).Replace('KagiPlugin',"Kagi$kind"))
 $compilation=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create("Kagi$kind",[Microsoft.CodeAnalysis.SyntaxTree[]]@($tree),$metadata,$options)
 $stream=[IO.MemoryStream]::new()
 $build=$compilation.Emit($stream)
 if(!$build.Success){throw ($build.Diagnostics -join "`n")}
 $staged=Join-Path $dir "$dll.new"
 [IO.File]::WriteAllBytes($staged,$stream.ToArray())
 if(Test-Path "$dir\$dll"){Move-Item -LiteralPath "$dir\$dll" -Destination "$staged.previous" -Force}
 Move-Item -LiteralPath $staged -Destination "$dir\$dll"
 Copy-Item -LiteralPath "$PSScriptRoot\$kind.png" -Destination "$dir\icon.png" -Force
 if(Test-Path "$dir\plugin.json"){continue}
 @{ID=$ids[$kind];ActionKeyword=$key;Name="Kagi $kind";Description="Kagi $kind via kagi-cli";Author='Microck';Version='1.0.0';Language='csharp';ExecuteFileName=$dll;IcoPath='icon.png';Website='https://github.com/Microck/flow-launcher-kagi'}|ConvertTo-Json|Set-Content "$dir\plugin.json"
}
