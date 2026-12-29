using System;
using System.IO;
using System.Drawing;
using System.Reflection;
using System.Threading.Tasks;

namespace PhoenixVision
{
    // Utilise la projection .NET de Windows.Data.Pdf pour éviter les appels
    // directs aux tables de méthodes WinRT.
    public static class NativeWindowsPdfEngine
    {
        private static class Runtime
        {
            internal static readonly Assembly Windows = Assembly.Load(
                "System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            internal static readonly Type Document = WinType("Windows.Data.Pdf.PdfDocument");
            internal static readonly Type Page = WinType("Windows.Data.Pdf.PdfPage");
            internal static readonly Type Options = WinType("Windows.Data.Pdf.PdfPageRenderOptions");
            internal static readonly Type RandomStream = WinType("Windows.Storage.Streams.IRandomAccessStream");
            internal static readonly Type MemoryStream = WinType("Windows.Storage.Streams.InMemoryRandomAccessStream");
            internal static readonly Type Streams = Windows.GetType("System.IO.WindowsRuntimeStreamExtensions", true);
            internal static readonly Type Async = Windows.GetType("System.WindowsRuntimeSystemExtensions", true);
            internal static readonly MethodInfo ToRandom = Streams.GetMethod("AsRandomAccessStream");
            internal static readonly MethodInfo ToRead = FindMethod(Streams, "AsStreamForRead", 1);
            internal static readonly MethodInfo Load = Document.GetMethod("LoadFromStreamAsync", new Type[] { RandomStream });
            internal static readonly MethodInfo GetPage = Document.GetMethod("GetPage");
            internal static readonly MethodInfo Render = FindMethod(Page, "RenderToStreamAsync", 2);
            internal static readonly MethodInfo InputAt = RandomStream.GetMethod("GetInputStreamAt");
            internal static readonly MethodInfo OperationTask = FindTask(true);
            internal static readonly MethodInfo ActionTask = FindTask(false);

            private static Type WinType(string name)
            {
                return Type.GetType(name + ", Windows, ContentType=WindowsRuntime", true);
            }

            private static MethodInfo FindMethod(Type type, string name, int count)
            {
                foreach (MethodInfo method in type.GetMethods())
                    if (method.Name == name && method.GetParameters().Length == count) return method;
                throw new MissingMethodException(type.FullName, name);
            }

            private static MethodInfo FindTask(bool operation)
            {
                foreach (MethodInfo method in Async.GetMethods())
                {
                    if (method.Name != "AsTask" || method.GetParameters().Length != 1) continue;
                    string parameter = method.GetParameters()[0].ParameterType.Name;
                    if (operation && method.IsGenericMethodDefinition && method.GetGenericArguments().Length == 1 &&
                        parameter.StartsWith("IAsyncOperation", StringComparison.Ordinal)) return method;
                    if (!operation && !method.IsGenericMethod && parameter == "IAsyncAction") return method;
                }
                throw new MissingMethodException("AsTask");
            }

            internal static object Wait(object operation, Type result, int timeout)
            {
                MethodInfo method = result == null ? ActionTask : OperationTask.MakeGenericMethod(result);
                Task task = (Task)method.Invoke(null, new object[] { operation });
                if (!task.Wait(Math.Max(1000, timeout)))
                {
                    try
                    {
                        Type info = WinType("Windows.Foundation.IAsyncInfo");
                        info.GetMethod("Cancel").Invoke(operation, null);
                        task.Wait(1000);
                    }
                    catch { }
                    throw new TimeoutException();
                }
                return result == null ? null : task.GetType().GetProperty("Result").GetValue(task, null);
            }
        }

        // Présente le début du PDF comme origine du flux pour les fichiers AI
        // qui contiennent des octets avant l'en-tête PDF.
        private sealed class PdfStream : Stream
        {
            private readonly Stream file;
            private readonly long origin;
            public PdfStream(Stream file, long origin) { this.file = file; this.origin = origin; file.Position = origin; }
            public override bool CanRead { get { return true; } }
            public override bool CanSeek { get { return true; } }
            public override bool CanWrite { get { return false; } }
            public override long Length { get { return file.Length - origin; } }
            public override long Position
            {
                get { return file.Position - origin; }
                set { if (value < 0) throw new ArgumentOutOfRangeException(); file.Position = checked(origin + value); }
            }
            public override int Read(byte[] buffer, int offset, int count) { return file.Read(buffer, offset, count); }
            public override long Seek(long offset, SeekOrigin seekOrigin)
            {
                long position = seekOrigin == SeekOrigin.Begin ? offset :
                    seekOrigin == SeekOrigin.Current ? checked(Position + offset) : checked(Length + offset);
                Position = position;
                return position;
            }
            public override void Flush() { }
            public override void SetLength(long value) { throw new NotSupportedException(); }
            public override void Write(byte[] buffer, int offset, int count) { throw new NotSupportedException(); }
            protected override void Dispose(bool disposing) { if (disposing) file.Dispose(); base.Dispose(disposing); }
        }

        private static long FindHeader(Stream stream)
        {
            byte[] bytes = new byte[Math.Min(65536, (int)Math.Min(Int32.MaxValue, stream.Length))];
            int length = 0, read;
            while (length < bytes.Length && (read = stream.Read(bytes, length, bytes.Length - length)) > 0) length += read;
            for (int i = 0; i + 7 < length; i++)
                if (bytes[i] == '%' && bytes[i + 1] == 'P' && bytes[i + 2] == 'D' && bytes[i + 3] == 'F' &&
                    bytes[i + 4] == '-' && bytes[i + 5] >= '0' && bytes[i + 5] <= '9' && bytes[i + 6] == '.')
                    return i;
            return -1;
        }

        public static bool HasPdfContent(string path)
        {
            try { using (FileStream file = File.OpenRead(path)) return FindHeader(file) >= 0; }
            catch { return false; }
        }

        public static bool IsAvailable()
        {
            try { return Runtime.Load != null && Runtime.Render != null && Runtime.ToRandom != null && Runtime.ToRead != null; }
            catch { return false; }
        }

        private static void Close(object value)
        {
            IDisposable disposable = value as IDisposable;
            if (disposable != null) try { disposable.Dispose(); } catch { }
        }

        private static object Open(Stream stream, int timeout, out object random)
        {
            random = Runtime.ToRandom.Invoke(null, new object[] { stream });
            object operation = Runtime.Load.Invoke(null, new object[] { random });
            return Runtime.Wait(operation, Runtime.Document, timeout);
        }

        public static int GetPageCount(string path)
        {
            object random = null;
            try
            {
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    long offset = FindHeader(file);
                    if (offset < 0) return 1;
                    using (PdfStream stream = new PdfStream(file, offset))
                    {
                        object document = Open(stream, 8000, out random);
                        uint count = (uint)Runtime.Document.GetProperty("PageCount").GetValue(document, null);
                        return count > 0 && count <= Int32.MaxValue ? (int)count : 1;
                    }
                }
            }
            catch { return 1; }
            finally { Close(random); }
        }

        public static Bitmap RenderPageToBitmap(string path, int pageNumber, int maxBox, int timeoutMs)
        {
            try
            {
                using (FileStream file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                    return RenderPageToBitmap(file, pageNumber, maxBox, timeoutMs);
            }
            catch { return null; }
        }

        public static Bitmap RenderPageToBitmap(Stream file, int pageNumber, int maxBox, int timeoutMs)
        {
            object random = null, page = null, output = null, input = null;
            try
            {
                {
                    file.Position = 0;
                    long offset = FindHeader(file);
                    if (offset < 0) return null;
                    using (PdfStream stream = new PdfStream(file, offset))
                    {
                        object document = Open(stream, timeoutMs, out random);
                        uint count = (uint)Runtime.Document.GetProperty("PageCount").GetValue(document, null);
                        if (count == 0 || pageNumber < 1 || (uint)pageNumber > count) return null;
                        page = Runtime.GetPage.Invoke(document, new object[] { (uint)(pageNumber - 1) });
                        object size = Runtime.Page.GetProperty("Size").GetValue(page, null);
                        double width = Convert.ToDouble(size.GetType().GetProperty("Width").GetValue(size, null));
                        double height = Convert.ToDouble(size.GetType().GetProperty("Height").GetValue(size, null));
                        if (width <= 0 || height <= 0 || double.IsNaN(width) || double.IsNaN(height)) return null;
                        int box = Math.Max(64, Math.Min(3200, maxBox));
                        uint destinationWidth = (uint)Math.Max(1, Math.Round(width * box / Math.Max(width, height)));
                        object options = Activator.CreateInstance(Runtime.Options);
                        Runtime.Options.GetProperty("DestinationWidth").SetValue(options, destinationWidth, null);
                        output = Activator.CreateInstance(Runtime.MemoryStream);
                        object action = Runtime.Render.Invoke(page, new object[] { output, options });
                        Runtime.Wait(action, null, timeoutMs);
                        input = Runtime.InputAt.Invoke(output, new object[] { (ulong)0 });
                        using (Stream imageStream = (Stream)Runtime.ToRead.Invoke(null, new object[] { input }))
                        using (Image image = Image.FromStream(imageStream, false, false))
                            return new Bitmap(image);
                    }
                }
            }
            catch { return null; }
            finally { Close(input); Close(output); Close(page); Close(random); }
        }
    }
}
