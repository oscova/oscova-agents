using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text.Encodings.Web;
using System.Text.Json;
using Vosk;

namespace Oscova.Agents.Plugins.LiveVoice;

/// <summary>Loads the native files installed from Vosk's NuGet and passes Unicode strings to its UTF-8 C API.</summary>
internal static class VoskLibrary
{
    private static readonly Lock Sync = new();
    private static nint _library;
    private static readonly JsonSerializerOptions GrammarJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static void Load(string pluginDirectory)
    {
        lock (Sync)
        {
            if (_library != 0) { return; }

            // Vosk packages one universal macOS library and uses the installer runtime identifier elsewhere.
            string platform = OperatingSystem.IsMacOS() ? "osx-universal" : AgentPluginLoader.SupportedRuntimeIdentifier;
            string file = OperatingSystem.IsWindows() ? "libvosk.dll" : OperatingSystem.IsMacOS() ? "libvosk.dylib" : "libvosk.so";
            string packages = Path.Combine(pluginDirectory, "packages", "vosk");
            string version = Directory.EnumerateDirectories(packages).Single();
            string path = Path.Combine(version, "build", "lib", platform, file);
            _library = NativeLibrary.Load(path, typeof(Model).Assembly, DllImportSearchPath.UseDllDirectoryForDependencies);
            NativeLibrary.SetDllImportResolver(typeof(Model).Assembly, Resolve);
            NativeLibrary.SetDllImportResolver(typeof(VoskLibrary).Assembly, Resolve);
        }
    }

    private static nint Resolve(string name, Assembly assembly, DllImportSearchPath? search) => name == "libvosk" ? _library : 0;

    // The pinned managed binding marshals string arguments as Windows ANSI. Keep lifetime and audio decoding in Vosk.
    internal static Model OpenModel(string path)
    {
        nint handle = NewModel(path);
        return handle != 0 ? WrapModel(handle) : throw new InvalidDataException($"Vosk could not load the model at '{path}'.");
    }

    internal static VoskRecognizer OpenWake(Model model, string phrase)
    {
        foreach (string word in phrase.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (FindWord(GetModelHandle(model), word) < 0)
            {
                throw new ArgumentException($"The selected speech model has no word '{word}'. Choose another wake phrase.", nameof(phrase));
            }
        }

        string grammar = JsonSerializer.Serialize(new[] { phrase, "[unk]" }, GrammarJson);
        nint handle = NewGrammar(GetModelHandle(model), 16000, grammar);
        if (handle == 0) { throw new InvalidDataException("Vosk could not open the wake phrase grammar."); }

        var recognizer = WrapRecognizer(handle);
        recognizer.SetWords(true);
        recognizer.SetPartialWords(true);
        return recognizer;
    }

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern Model WrapModel(nint handle);

    [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
    private static extern VoskRecognizer WrapRecognizer(nint handle);

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "handle")]
    private static extern ref HandleRef GetModelHandle(Model model);

    [DllImport("libvosk", EntryPoint = "vosk_model_new", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint NewModel([MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    [DllImport("libvosk", EntryPoint = "vosk_model_find_word", CallingConvention = CallingConvention.Cdecl)]
    private static extern int FindWord(HandleRef model, [MarshalAs(UnmanagedType.LPUTF8Str)] string word);

    [DllImport("libvosk", EntryPoint = "vosk_recognizer_new_grm", CallingConvention = CallingConvention.Cdecl)]
    private static extern nint NewGrammar(HandleRef model, float sampleRate, [MarshalAs(UnmanagedType.LPUTF8Str)] string grammar);
}
