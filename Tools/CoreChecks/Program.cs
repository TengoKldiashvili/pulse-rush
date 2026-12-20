using System;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using NUnit.Framework;
using PulseRush.Tests;

int passed = 0, failed = 0;
var suite = new CoreRulesTests();
foreach (MethodInfo method in typeof(CoreRulesTests).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
{
    foreach (TestCaseAttribute testCase in method.GetCustomAttributes<TestCaseAttribute>()) Run(method, testCase.Arguments);
    if (method.GetCustomAttribute<TestAttribute>() != null) Run(method, Array.Empty<object>());
}
Console.WriteLine($"{passed} passed, {failed} failed.");
return failed > 0 ? 1 : 0;

void Run(MethodInfo method, object[] arguments)
{
    string label = method.Name + (arguments.Length == 0 ? "" : $" [{string.Join(", ", arguments)}]");
    try { method.Invoke(suite, arguments); Console.WriteLine("PASS " + label); passed++; }
    catch (Exception error) { Console.WriteLine("FAIL " + label + " " + (error.InnerException ?? error)); failed++; }
}

namespace UnityEngine
{
    // Bridge for the JSON codec that normally lives in the native Unity host.
    public static class JsonUtility
    {
        static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            IncludeFields = true,
            TypeInfoResolver = new DefaultJsonTypeInfoResolver
            {
                Modifiers = { info =>
                {
                    if (info.Kind == JsonTypeInfoKind.Object && info.CreateObject == null)
                        info.CreateObject = () => Activator.CreateInstance(info.Type, nonPublic: true);
                } }
            }
        };
        public static string ToJson(object value) => JsonSerializer.Serialize(value, Options);
        public static T FromJson<T>(string json)
        {
            try { return JsonSerializer.Deserialize<T>(json, Options); }
            catch (JsonException error) { throw new ArgumentException("Malformed JSON", error); }
        }
    }
}

namespace PulseRush
{
    internal static class PlatformSupport
    {
        public static void ProtectSave(string path) { } // Native protection is exercised on iOS.
    }
}
