#Requires -Version 7.6
using namespace Microsoft.CodeAnalysis.CSharp
using namespace Microsoft.CodeAnalysis.CSharp.Syntax

$ErrorActionPreference = 'Stop'
$methodLineLimit = 50
$classLineLimit = 300
$repository = Split-Path -Parent $PSScriptRoot

function New-Diagnostic($location, [string]$rule, [string]$message) {
    [pscustomobject]@{
        Path = [IO.Path]::GetRelativePath($repository, $location.Path)
        Line = $location.StartLinePosition.Line + 1
        Rule = $rule
        Message = $message
    }
}

function Get-LineCount($span) {
    $span.EndLinePosition.Line - $span.StartLinePosition.Line + 1
}

function Test-Summary($node) {
    foreach ($trivia in $node.GetLeadingTrivia()) {
        $documentation = $trivia.GetStructure()
        if ($documentation -isnot [DocumentationCommentTriviaSyntax]) {
            continue
        }

        foreach ($element in $documentation.Content) {
            if ($element -isnot [XmlElementSyntax] -or
                $element.StartTag.Name.LocalName.ValueText -cne 'summary' -or
                $element.EndTag.IsMissing -or $element.EndTag.Name.LocalName.ValueText -cne 'summary') {
                continue
            }

            foreach ($content in $element.Content) {
                if ($content -is [XmlElementSyntax] -or $content -is [XmlEmptyElementSyntax] -or
                    ($content -is [XmlTextSyntax] -and
                     -not [string]::IsNullOrWhiteSpace(($content.TextTokens.ValueText -join '')))) {
                    return $true
                }
            }
        }
    }

    return $false
}

function Get-EmbeddedStatement($node) {
    switch ($node) {
        { $_ -is [ElseClauseSyntax] } {
            if ($_.Statement -isnot [IfStatementSyntax]) {
                $_.Statement
            }
        }
        { $_ -is [IfStatementSyntax] -or $_ -is [ForStatementSyntax] -or
          $_ -is [CommonForEachStatementSyntax] -or $_ -is [WhileStatementSyntax] -or
          $_ -is [DoStatementSyntax] -or $_ -is [UsingStatementSyntax] -or
          $_ -is [LockStatementSyntax] -or $_ -is [FixedStatementSyntax] } {
            $_.Statement
        }
    }
}

function Get-DeclarationDiagnostics($node, $location) {
    $lines = Get-LineCount $location
    if ($node -is [BaseMethodDeclarationSyntax] -or $node -is [LocalFunctionStatementSyntax]) {
        if ($lines -gt $methodLineLimit) {
            New-Diagnostic $location 'FL001' "Длина метода — $lines строк, предел — $methodLineLimit."
        }

        if ($node -isnot [LocalFunctionStatementSyntax] -and -not (Test-Summary $node)) {
            New-Diagnostic $location 'FL003' 'Добавьте XML-комментарий с непустым <summary>.'
        }
    }

    if (($node -is [ClassDeclarationSyntax] -or
         ($node -is [RecordDeclarationSyntax] -and $node.ClassOrStructKeyword.ValueText -cne 'struct')) -and
        $lines -gt $classLineLimit) {
        New-Diagnostic $location 'FL002' "Длина объявления класса — $lines строк, предел — $classLineLimit."
    }
}

function Get-RazorSpan($node) {
    # Шаблон RenderFragment раскрывается между двумя директивами #line.
    $start = $node.GetFirstToken().GetLocation().GetMappedLineSpan()
    $end = $node.GetLastToken().GetLocation().GetMappedLineSpan()
    if ($start.HasMappedPath -and $end.HasMappedPath -and $start.Path -eq $end.Path) {
        [Microsoft.CodeAnalysis.FileLinePositionSpan]::new($start.Path, $start.StartLinePosition, $end.EndLinePosition)
    }
}

function Get-ComponentDiagnostics($tree, $root) {
    $component = $root.DescendantNodes() | Where-Object { $_ -is [ClassDeclarationSyntax] } | Select-Object -First 1
    $mappings = @($tree.GetLineMappings() | Where-Object { -not $_.IsHidden })
    $sourceLines = [Collections.Generic.HashSet[int]]::new()
    $firstLocation = $null
    foreach ($member in $component.Members) {
        $location = Get-RazorSpan $member
        if ($null -eq $location) {
            continue
        }

        $firstLocation ??= $location
        $physical = $member.GetLocation().GetLineSpan()
        $start = $mappings | Where-Object {
            $_.Span.Start.Line -le $physical.StartLinePosition.Line -and $_.Span.End.Line -ge $physical.StartLinePosition.Line
        } | Select-Object -First 1
        $end = $mappings | Where-Object {
            $_.Span.Start.Line -le $physical.EndLinePosition.Line -and $_.Span.End.Line -ge $physical.EndLinePosition.Line
        } | Select-Object -First 1
        for ($line = $start.MappedSpan.StartLinePosition.Line; $line -le $end.MappedSpan.EndLinePosition.Line; $line++) {
            [void]$sourceLines.Add($line)
        }
    }

    if ($sourceLines.Count -gt $classLineLimit) {
        New-Diagnostic $firstLocation 'FL002' "Длина C# в компоненте — $($sourceLines.Count) строк, предел — $classLineLimit."
    }
}

function Get-FileDiagnostics([IO.FileInfo]$file, [switch]$generatedRazor) {
    $options = [CSharpParseOptions]::Default.WithDocumentationMode('Parse')
    $tree = [CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $options, $file.FullName)
    $root = $tree.GetRoot()

    if ($generatedRazor) {
        Get-ComponentDiagnostics $tree $root
    }

    foreach ($node in $root.DescendantNodes()) {
        $statement = $null
        if ($node -is [StatementSyntax] -or $node -is [ElseClauseSyntax]) {
            $statement = Get-EmbeddedStatement $node
        }
        $declaration = $node -is [BaseMethodDeclarationSyntax] -or $node -is [LocalFunctionStatementSyntax] -or
            $node -is [ClassDeclarationSyntax] -or $node -is [RecordDeclarationSyntax]
        if (-not $declaration -and $null -eq $statement) {
            continue
        }

        if ($declaration) {
            $location = if ($generatedRazor) { Get-RazorSpan $node } else { $node.GetLocation().GetLineSpan() }
            if ($null -ne $location) {
                Get-DeclarationDiagnostics $node $location
            }
        }

        if ($null -ne $statement -and $statement -isnot [BlockSyntax]) {
            $location = $node.GetFirstToken().GetLocation().GetMappedLineSpan()
            if (-not $generatedRazor -or $location.HasMappedPath) {
                New-Diagnostic $location 'FL004' 'Заключите тело инструкции в фигурные скобки.'
            }
        }
    }
}

$generated = [IO.Directory]::CreateTempSubdirectory('flexrt-lint-')
try {
    $uiProject = Join-Path $repository 'src/FlexRt.Ui/FlexRt.Ui.csproj'
    dotnet build $uiProject --no-incremental --verbosity quiet -p:EmitCompilerGeneratedFiles=true "-p:CompilerGeneratedFilesOutputPath=$($generated.FullName)"
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    $razorFiles = @(Get-ChildItem -LiteralPath $generated.FullName -Recurse -File -Filter '*_razor.g.cs')
    if ($razorFiles.Count -eq 0) {
        throw 'Сборка не создала файлы C# для компонентов Razor.'
    }

    $diagnostics = @(
        Get-ChildItem -LiteralPath (Join-Path $repository 'src'), (Join-Path $repository 'tests') -Recurse -File -Filter '*.cs' |
            Where-Object { $_.FullName -notmatch '[\\/](?:bin|obj)[\\/]' } |
            ForEach-Object { Get-FileDiagnostics $_ }

        $razorFiles | ForEach-Object { Get-FileDiagnostics $_ -GeneratedRazor }
    )

    $diagnostics | Sort-Object Path, Line, Rule | ForEach-Object {
        '{0}({1}): {2}: {3}' -f $_.Path, $_.Line, $_.Rule, $_.Message
    }
    "Нарушений: $($diagnostics.Count)."
    if ($diagnostics.Count -gt 0) {
        exit 1
    }
}
finally {
    # Удаляем только временный каталог, созданный этим запуском.
    $resolved = (Resolve-Path -LiteralPath $generated.FullName).ProviderPath
    if ($resolved -eq $generated.FullName) {
        Remove-Item -LiteralPath $resolved -Recurse
    }
}
