// Lets C# 9 records / init-only setters compile in this assembly (same workaround as Core.Systems).
namespace System.Runtime.CompilerServices
{
    internal static class IsExternalInit
    {
    }
}
