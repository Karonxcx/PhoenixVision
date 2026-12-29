using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading.Tasks;

namespace PhoenixVision
{
    // Moteur OCR natif Windows 10/11 en C# direct via projection WinRT (0 processus PowerShell).
    // Prend en charge Arabe (ar-SA / ar), Français, Anglais et fusion multilingue automatique.
    public static class NativeWindowsOcrEngine
    {
        private static class Runtime
        {
            internal static readonly Assembly WinRt = Assembly.Load(
                "System.Runtime.WindowsRuntime, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b77a5c561934e089");
            internal static readonly Type OcrEngineType = WinType("Windows.Media.Ocr.OcrEngine");
            internal static readonly Type OcrResultType = WinType("Windows.Media.Ocr.OcrResult");
            internal static readonly Type BitmapDecoderType = WinType("Windows.Graphics.Imaging.BitmapDecoder");
            internal static readonly Type SoftwareBitmapType = WinType("Windows.Graphics.Imaging.SoftwareBitmap");
            internal static readonly Type RandomStreamType = WinType("Windows.Storage.Streams.IRandomAccessStream");
            internal static readonly Type LanguageType = WinType("Windows.Globalization.Language");
            internal static readonly Type StreamsExt = WinRt.GetType("System.IO.WindowsRuntimeStreamExtensions", true);
            internal static readonly Type AsyncExt = WinRt.GetType("System.WindowsRuntimeSystemExtensions", true);

            internal static readonly MethodInfo AsRandomStream = StreamsExt.GetMethod("AsRandomAccessStream");
            internal static readonly MethodInfo CreateDecoder = BitmapDecoderType.GetMethod("CreateAsync", new Type[] { RandomStreamType });
            internal static readonly MethodInfo GetSoftwareBitmap = FindMethod(BitmapDecoderType, "GetSoftwareBitmapAsync", 0);
            internal static readonly MethodInfo RecognizeAsync = OcrEngineType.GetMethod("RecognizeAsync", new Type[] { SoftwareBitmapType });
            internal static readonly MethodInfo TryCreateFromLanguage = OcrEngineType.GetMethod("TryCreateFromLanguage", new Type[] { LanguageType });
            internal static readonly MethodInfo TryCreateFromProfile = OcrEngineType.GetMethod("TryCreateFromUserProfileLanguages", Type.EmptyTypes);
            internal static readonly PropertyInfo AvailLanguagesProp = OcrEngineType.GetProperty("AvailableRecognizerLanguages");
            internal static readonly MethodInfo OperationTask = FindOperationAsTask();

            private static Type WinType(string name)
            {
                return Type.GetType(name + ", Windows, ContentType=WindowsRuntime", true);
            }

            private static MethodInfo FindMethod(Type type, string name, int paramCount)
            {
                MethodInfo[] methods = type.GetMethods();
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == name && methods[i].GetParameters().Length == paramCount)
                        return methods[i];
                }
                throw new MissingMethodException(type.FullName, name);
            }

            private static MethodInfo FindOperationAsTask()
            {
                MethodInfo[] methods = AsyncExt.GetMethods();
                for (int i = 0; i < methods.Length; i++)
                {
                    MethodInfo m = methods[i];
                    if (m.Name != "AsTask" || !m.IsGenericMethodDefinition || m.GetGenericArguments().Length != 1) continue;
                    ParameterInfo[] ps = m.GetParameters();
                    if (ps.Length == 1 && ps[0].ParameterType.Name.StartsWith("IAsyncOperation", StringComparison.Ordinal))
                        return m;
                }
                throw new MissingMethodException("AsTask");
            }

            internal static object WaitOp(object winRtOp, Type resultType, int timeoutMs)
            {
                MethodInfo generic = OperationTask.MakeGenericMethod(resultType);
                Task task = (Task)generic.Invoke(null, new object[] { winRtOp });
                if (!task.Wait(Math.Max(1500, timeoutMs)))
                {
                    try
                    {
                        Type info = WinType("Windows.Foundation.IAsyncInfo");
                        info.GetMethod("Cancel").Invoke(winRtOp, null);
                        task.Wait(500);
                    }
                    catch { }
                    throw new TimeoutException("Delai OCR depasse.");
                }
                return task.GetType().GetProperty("Result").GetValue(task, null);
            }
        }

        private static void SafeDispose(object obj)
        {
            IDisposable disp = obj as IDisposable;
            if (disp != null)
            {
                try { disp.Dispose(); } catch { }
            }
        }

        public static bool IsAvailable()
        {
            try { return Runtime.OcrEngineType != null && Runtime.RecognizeAsync != null; }
            catch { return false; }
        }

        public static string GetInstalledLanguages()
        {
            try
            {
                IEnumerable avail = Runtime.AvailLanguagesProp.GetValue(null, null) as IEnumerable;
                if (avail == null) return "Aucun pack OCR Windows detecte";
                List<string> tags = new List<string>();
                PropertyInfo tagProp = Runtime.LanguageType.GetProperty("LanguageTag");
                foreach (object lang in avail)
                {
                    string tag = tagProp.GetValue(lang, null) as string;
                    if (!string.IsNullOrEmpty(tag)) tags.Add(tag);
                }
                return tags.Count > 0 ? string.Join(", ", tags.ToArray()) : "Aucun pack OCR Windows detecte";
            }
            catch
            {
                return "Indisponible";
            }
        }

        private static List<object> CreateEngines(string langPref)
        {
            List<object> engines = new List<object>();
            HashSet<string> usedTags = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            IEnumerable avail = Runtime.AvailLanguagesProp.GetValue(null, null) as IEnumerable;
            PropertyInfo tagProp = Runtime.LanguageType.GetProperty("LanguageTag");
            PropertyInfo engLangProp = Runtime.OcrEngineType.GetProperty("RecognizerLanguage");

            List<object> availList = new List<object>();
            if (avail != null)
            {
                foreach (object item in avail) availList.Add(item);
            }

            Action<object> addByLangObj = (langObj) =>
            {
                if (langObj == null) return;
                string tag = tagProp.GetValue(langObj, null) as string;
                if (string.IsNullOrEmpty(tag) || usedTags.Contains(tag)) return;
                object eng = Runtime.TryCreateFromLanguage.Invoke(null, new object[] { langObj });
                if (eng != null)
                {
                    engines.Add(eng);
                    usedTags.Add(tag);
                }
            };

            string pref = (langPref ?? "auto").Trim().ToLowerInvariant();
            if (pref.Length > 0 && pref != "auto")
            {
                for (int i = 0; i < availList.Count; i++)
                {
                    string tag = tagProp.GetValue(availList[i], null) as string;
                    if (tag != null && tag.ToLowerInvariant().StartsWith(pref))
                    {
                        addByLangObj(availList[i]);
                        break;
                    }
                }
            }

            if (engines.Count == 0)
            {
                object prof = Runtime.TryCreateFromProfile.Invoke(null, null);
                if (prof != null)
                {
                    engines.Add(prof);
                    object rl = engLangProp != null ? engLangProp.GetValue(prof, null) : null;
                    string rTag = rl != null ? (tagProp.GetValue(rl, null) as string) : null;
                    if (!string.IsNullOrEmpty(rTag)) usedTags.Add(rTag);
                }

                if (pref.Length == 0 || pref == "auto")
                {
                    string[] priority = new string[] { "ar", "fr", "en" };
                    for (int p = 0; p < priority.Length; p++)
                    {
                        for (int i = 0; i < availList.Count; i++)
                        {
                            string tag = tagProp.GetValue(availList[i], null) as string;
                            if (tag != null && tag.ToLowerInvariant().StartsWith(priority[p]))
                            {
                                addByLangObj(availList[i]);
                                break;
                            }
                        }
                    }
                    if (engines.Count == 0 && availList.Count > 0)
                    {
                        addByLangObj(availList[0]);
                    }
                }
            }

            return engines;
        }

        public static OcrScanResult RecognizeBitmap(Bitmap sourceBmp, string langPref, int timeoutMs)
        {
            OcrScanResult result = new OcrScanResult();
            if (sourceBmp == null || sourceBmp.Width < 8 || sourceBmp.Height < 8) return result;

            object randomStream = null;
            object softwareBitmap = null;

            try
            {
                List<object> engines = CreateEngines(langPref);
                if (engines.Count == 0)
                {
                    result.ErrorMessage = "NO_LANG_PACK";
                    return result;
                }

                const int MaxOcrDim = 2000;
                float scaleBack = 1.0f;
                int targetW = sourceBmp.Width;
                int targetH = sourceBmp.Height;

                if (targetW > MaxOcrDim || targetH > MaxOcrDim)
                {
                    float down = Math.Min((float)MaxOcrDim / targetW, (float)MaxOcrDim / targetH);
                    targetW = Math.Max(16, (int)Math.Round(targetW * down));
                    targetH = Math.Max(16, (int)Math.Round(targetH * down));
                    scaleBack = (float)sourceBmp.Width / (float)targetW;
                }

                using (MemoryStream pngMem = new MemoryStream())
                {
                    using (Bitmap cleanBmp = new Bitmap(targetW, targetH, PixelFormat.Format32bppArgb))
                    {
                        using (Graphics g = Graphics.FromImage(cleanBmp))
                        {
                            g.Clear(Color.White);
                            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                            g.DrawImage(sourceBmp, 0, 0, targetW, targetH);
                        }
                        cleanBmp.Save(pngMem, ImageFormat.Png);
                    }
                    pngMem.Position = 0;

                    randomStream = Runtime.AsRandomStream.Invoke(null, new object[] { pngMem });
                    object decOp = Runtime.CreateDecoder.Invoke(null, new object[] { randomStream });
                    object decoder = Runtime.WaitOp(decOp, Runtime.BitmapDecoderType, timeoutMs);
                    object bmpOp = Runtime.GetSoftwareBitmap.Invoke(decoder, null);
                    softwareBitmap = Runtime.WaitOp(bmpOp, Runtime.SoftwareBitmapType, timeoutMs);

                    List<RectangleF> seenBoxes = new List<RectangleF>();
                    int lineIdx = 0;

                    for (int eIdx = 0; eIdx < engines.Count; eIdx++)
                    {
                        object recOp = Runtime.RecognizeAsync.Invoke(engines[eIdx], new object[] { softwareBitmap });
                        object ocrRes = Runtime.WaitOp(recOp, Runtime.OcrResultType, timeoutMs);
                        if (ocrRes == null) continue;

                        IEnumerable lines = ocrRes.GetType().GetProperty("Lines").GetValue(ocrRes, null) as IEnumerable;
                        if (lines == null) continue;

                        foreach (object line in lines)
                        {
                            bool addedInLine = false;
                            IEnumerable words = line.GetType().GetProperty("Words").GetValue(line, null) as IEnumerable;
                            if (words == null) continue;

                            foreach (object w in words)
                            {
                                string rawWord = w.GetType().GetProperty("Text").GetValue(w, null) as string;
                                if (string.IsNullOrEmpty(rawWord)) continue;
                                string cleanWord = rawWord.Replace("\r", " ").Replace("\n", " ").Replace("\t", " ").Trim();
                                if (cleanWord.Length == 0) continue;

                                object rectObj = w.GetType().GetProperty("BoundingRect").GetValue(w, null);
                                Type rt = rectObj.GetType();
                                float rx = Convert.ToSingle(rt.GetProperty("X").GetValue(rectObj, null));
                                float ry = Convert.ToSingle(rt.GetProperty("Y").GetValue(rectObj, null));
                                float rw = Convert.ToSingle(rt.GetProperty("Width").GetValue(rectObj, null));
                                float rh = Convert.ToSingle(rt.GetProperty("Height").GetValue(rectObj, null));
                                if (rw <= 0f || rh <= 0f) continue;

                                float cx = rx + rw * 0.5f;
                                float cy = ry + rh * 0.5f;
                                bool dup = false;
                                for (int s = 0; s < seenBoxes.Count; s++)
                                {
                                    RectangleF sb = seenBoxes[s];
                                    if (cx >= sb.X && cx <= sb.Right && cy >= sb.Y && cy <= sb.Bottom)
                                    {
                                        dup = true;
                                        break;
                                    }
                                }

                                if (!dup)
                                {
                                    seenBoxes.Add(new RectangleF(rx, ry, rw, rh));
                                    RectangleF scaled = new RectangleF(rx * scaleBack, ry * scaleBack, rw * scaleBack, rh * scaleBack);
                                    result.Words.Add(new OcrWord(lineIdx, scaled, cleanWord));
                                    addedInLine = true;
                                }
                            }
                            if (addedInLine) lineIdx++;
                        }
                    }
                }
            }
            catch (TargetInvocationException tex)
            {
                result.ErrorMessage = tex.InnerException != null ? tex.InnerException.Message : tex.Message;
            }
            catch (Exception ex)
            {
                result.ErrorMessage = ex.Message;
            }
            finally
            {
                SafeDispose(softwareBitmap);
                SafeDispose(randomStream);
            }

            return result;
        }
    }
}
