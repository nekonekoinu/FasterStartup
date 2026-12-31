# Makes FasterStartup.Harmony.dll from the 0Harmony.dll of Harmony 2.2.2 (NuGet: Lib.Harmony 2.2.2, net472 or as shipped
# with mods), a copy that keeps to itself. Two names are changed, no code:
# - The assembly. Mono gives a library that asks for "0Harmony" the first one that was loaded, whatever its version, and
#   this one is loaded before any mod: mods made for a newer Harmony failed with a MissingMethodException.
# - The type in which all copies of Harmony keep their patches. Harmony 2.4.3 cannot read what 2.2.2 writes there.
# Usage: pwsh rename.ps1 <0Harmony.dll> <Mono.Cecil.dll>
param([Parameter(Mandatory)][string]$Harmony, [Parameter(Mandatory)][string]$Cecil)
$ErrorActionPreference = 'Stop'
Add-Type -Path $Cecil
$assembly = [Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path $Harmony).Path)
$assembly.Name.Name = 'FasterStartup.Harmony'
$assembly.MainModule.Name = 'FasterStartup.Harmony.dll'
$changed = 0
foreach ($method in $assembly.MainModule.GetType('HarmonyLib.HarmonySharedState').Methods) {
    foreach ($instruction in $method.Body.Instructions) {
        if ($instruction.Operand -is [string] -and $instruction.Operand -ceq 'HarmonySharedState') {
            $instruction.Operand = 'FasterStartupHarmonyState'
            $changed++
        }
    }
}
if ($changed -ne 4) { throw "$changed uses of the name of the shared state instead of 4" }
$assembly.Write((Join-Path $PSScriptRoot 'FasterStartup.Harmony.dll'))
$assembly.Dispose()
