// SPDX-License-Identifier: MPL-2.0

using BlackSharp.Core.Globalization;
using BlackSharp.HardwareMonitoring.Contracts.Protocol;
using System.Globalization;
using System.Reflection;

namespace BlackSharp.HardwareMonitoring.Contracts.Tests.Protocol
{
    /// <summary>
    /// Verifies the public data contracts consumed by clients, services, and exported reports.
    /// </summary>
    [TestClass]
    public sealed class PublicDataContractsTests
    {
        #region Public

        /// <summary>
        /// Verifies that every constructible data contract exposes working property accessors.
        /// </summary>
        [TestMethod]
        public void ConstructibleDataContractPropertiesRoundTripValues()
        {
            // Arrange
            var assembly            = typeof(HardwareMonitorSnapshot).Assembly;
            int exercisedProperties = 0;

            // Act and assert
            foreach (var type in assembly.GetExportedTypes()
                         .Where(type => type.IsClass
                                     && !type.IsAbstract
                                     && type.GetConstructor(Type.EmptyTypes) != null)
                         .OrderBy(type => type.FullName, StringComparer.Ordinal))
            {
                var instance = Activator.CreateInstance(type);

                foreach (var property in type.GetProperties(BindingFlags.Instance | BindingFlags.Public)
                             .Where(property => property.CanRead
                                             && property.CanWrite
                                             && property.GetIndexParameters().Length == 0))
                {
                    var value = CreateValue(property.PropertyType);

                    property.SetValue(instance, value);

                    Assert.AreEqual(value, property.GetValue(instance), $"{type.FullName}.{property.Name}");

                    exercisedProperties++;
                }
            }

            Assert.IsGreaterThanOrEqualTo(100, exercisedProperties);
        }

        /// <summary>
        /// Verifies command-result factories, cloning, and culture application edge cases.
        /// </summary>
        [TestMethod]
        [DoNotParallelize] // Changes the process-wide default cultures.
        public void ContractHelpersPreserveValuesAndValidateArguments()
        {
            // Arrange
            var originalCulture          = CultureInfo.CurrentCulture;
            var originalUICulture        = CultureInfo.CurrentUICulture;
            var originalDefaultCulture   = CultureInfo.DefaultThreadCurrentCulture;
            var originalDefaultUICulture = CultureInfo.DefaultThreadCurrentUICulture;
            var culture                  = CultureInfo.GetCultureInfo("en-US");

            try
            {
                // Act and assert
                CultureUtilities.SetCurrent(culture);

                Assert.AreEqual(culture, CultureInfo.CurrentCulture               );
                Assert.AreEqual(culture, CultureInfo.CurrentUICulture             );
                Assert.AreEqual(culture, CultureInfo.DefaultThreadCurrentCulture  );
                Assert.AreEqual(culture, CultureInfo.DefaultThreadCurrentUICulture);

                Assert.ThrowsExactly<ArgumentNullException>(() => CultureUtilities.SetCurrent(null));

                var successful = HardwareMonitorCommandResult.Successful(null);
                var failed     = HardwareMonitorCommandResult.Failed(null);

                Assert.IsTrue(successful.IsSuccess);

                Assert.AreEqual(string.Empty, successful.Message);

                Assert.IsFalse(failed.IsSuccess);

                Assert.AreEqual(string.Empty, failed.Message);
            }
            finally
            {
                CultureInfo.CurrentCulture                = originalCulture;
                CultureInfo.CurrentUICulture              = originalUICulture;
                CultureInfo.DefaultThreadCurrentCulture   = originalDefaultCulture;
                CultureInfo.DefaultThreadCurrentUICulture = originalDefaultUICulture;
            }
        }

        #endregion

        #region Private

        private static object CreateValue(Type type)
        {
            var underlyingType = Nullable.GetUnderlyingType(type);

            if (underlyingType != null)
            {
                return CreateValue(underlyingType);
            }

            if (type == typeof(string))
            {
                return "value";
            }

            if (type == typeof(bool))
            {
                return true;
            }

            if (type == typeof(int))
            {
                return 7;
            }

            if (type == typeof(long))
            {
                return 7L;
            }

            if (type == typeof(float))
            {
                return 1.5f;
            }

            if (type == typeof(double))
            {
                return 1.5d;
            }

            if (type == typeof(TimeSpan))
            {
                return TimeSpan.FromSeconds(7);
            }

            if (type == typeof(DateTime))
            {
                return new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
            }

            if (type == typeof(DateTimeOffset))
            {
                return new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
            }

            if (type == typeof(Guid))
            {
                return new Guid("01234567-89ab-cdef-0123-456789abcdef");
            }

            if (type.IsEnum)
            {
                var values = Enum.GetValues(type);

                return values.GetValue(values.Length > 1 ? 1 : 0);
            }

            if (type.IsArray)
            {
                return Array.CreateInstance(type.GetElementType(), 0);
            }

            if (type.IsGenericType)
            {
                var genericTypeDefinition = type.GetGenericTypeDefinition();

                if (genericTypeDefinition == typeof(List<>)
                 || genericTypeDefinition == typeof(IList<>)
                 || genericTypeDefinition == typeof(IReadOnlyList<>)
                 || genericTypeDefinition == typeof(IEnumerable<>)
                 || genericTypeDefinition == typeof(ICollection<>))
                {
                    return Activator.CreateInstance(typeof(List<>).MakeGenericType(type.GetGenericArguments()[0]));
                }

                if (genericTypeDefinition == typeof(Dictionary<, >)
                 || genericTypeDefinition == typeof(IDictionary<, >)
                 || genericTypeDefinition == typeof(IReadOnlyDictionary<, >))
                {
                    return Activator.CreateInstance(typeof(Dictionary<, >).MakeGenericType(type.GetGenericArguments()));
                }
            }

            if (type.GetConstructor(Type.EmptyTypes) != null)
            {
                return Activator.CreateInstance(type);
            }

            return type.IsValueType ? Activator.CreateInstance(type) : null;
        }

        #endregion
    }
}
