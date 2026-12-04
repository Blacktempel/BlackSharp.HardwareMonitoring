// SPDX-License-Identifier: MPL-2.0

#if NETFRAMEWORK
namespace System.Runtime.CompilerServices
{
    /// <summary>
    /// Enables init-only properties on target frameworks that predate the runtime marker type.
    /// </summary>
    internal static class IsExternalInit
    {
    }
}
#endif
