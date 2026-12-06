using System;
using System.IO;
using UnityEngine;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System.Runtime.InteropServices;
#endif

namespace SoulBind.Utility
{
    /// <summary>
    /// Asks the player for a picture file and loads it as a square. One place for the platform differences:
    /// Android uses the NativeGallery plugin (it deals with permissions and the system photo picker), Windows
    /// calls the system Open dialog, and the Editor uses its own file panel. Other platforms are not supported
    /// (<see cref="IsSupported"/> is false), so the menu hides the upload button there.
    /// </summary>
    public static class ImagePicker
    {
#if UNITY_ANDROID || UNITY_STANDALONE_WIN || UNITY_EDITOR
        public static bool IsSupported => true;
#else
        public static bool IsSupported => false;
#endif

        /// <summary>
        /// Opens the picker. onPath gets the chosen file's path, or null if the player cancelled or nothing could
        /// be opened. On Windows and in the Editor the dialog blocks, so onPath runs before Pick returns.
        /// </summary>
        public static void Pick(Action<string> onPath)
        {
            if (onPath == null)
                return;
#if UNITY_EDITOR
            string path = UnityEditor.EditorUtility.OpenFilePanel("Choose a profile picture", "", "png,jpg,jpeg");
            onPath(string.IsNullOrEmpty(path) ? null : path);
#elif UNITY_ANDROID
            if (NativeGallery.IsMediaPickerBusy())
            {
                onPath(null);
                return;
            }
            NativeGallery.GetImageFromGallery(p => onPath(string.IsNullOrEmpty(p) ? null : p),
                "Choose a profile picture", "image/*");
#elif UNITY_STANDALONE_WIN
            onPath(WindowsOpenDialog());
#else
            onPath(null);
#endif
        }

        /// <summary>
        /// Reads the picture at path, cuts the biggest centred square out of it and scales that to size x size.
        /// Returns a new readable texture (the caller owns it), or null if the file is missing or not an image.
        /// </summary>
        public static Texture2D LoadSquare(string path, int size)
        {
            Texture2D source = null;
            try
            {
                if (string.IsNullOrEmpty(path) || !File.Exists(path))
                    return null;
#if UNITY_ANDROID && !UNITY_EDITOR
                // The plugin shrinks the photo while decoding (a 12 MP one is never held at full size) and turns it
                // upright using its EXIF orientation. 512 leaves the crop enough to scale down from.
                source = NativeGallery.LoadImageAtPath(path, 512, false, false);
#else
                source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!source.LoadImage(File.ReadAllBytes(path), false))
                {
                    DestroyTexture(source);
                    source = null;
                }
#endif
                return source != null ? CropToSquare(source, size) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Profile picture could not be loaded: " + e.Message);
                return null;
            }
            finally
            {
                DestroyTexture(source);
            }
        }

        // Cuts the centred square and halves it with bilinear blits until it is size, so a big photo is averaged
        // down instead of skipping pixels (one jump from 4000 px to 256 would look jagged).
        private static Texture2D CropToSquare(Texture2D source, int size)
        {
            int w = source.width;
            int h = source.height;
            if (w < 1 || h < 1)
                return null;
            int side = Mathf.Min(w, h);
            Vector2 scale = new Vector2(side / (float)w, side / (float)h);
            Vector2 offset = new Vector2((1f - scale.x) * 0.5f, (1f - scale.y) * 0.5f);
            source.filterMode = FilterMode.Bilinear;

            int step = Mathf.Max(size, side / 2);
            RenderTexture current = RenderTexture.GetTemporary(step, step, 0, RenderTextureFormat.ARGB32);
            current.filterMode = FilterMode.Bilinear;
            Graphics.Blit(source, current, scale, offset);
            while (step > size)
            {
                step = Mathf.Max(size, step / 2);
                RenderTexture next = RenderTexture.GetTemporary(step, step, 0, RenderTextureFormat.ARGB32);
                next.filterMode = FilterMode.Bilinear;
                Graphics.Blit(current, next);
                RenderTexture.ReleaseTemporary(current);
                current = next;
            }

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = current;
            Texture2D result = new Texture2D(step, step, TextureFormat.RGBA32, false);
            result.ReadPixels(new Rect(0f, 0f, step, step), 0, 0);
            result.Apply(false);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(current);
            return result;
        }

        private static void DestroyTexture(Texture2D texture)
        {
            if (texture != null)
                UnityEngine.Object.Destroy(texture);
        }

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // Unity has no file dialog at runtime, so this asks Windows for the standard Open box (comdlg32).
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int StructSize;
            public IntPtr Owner;
            public IntPtr Instance;
            public string Filter;
            public string CustomFilter;
            public int MaxCustomFilter;
            public int FilterIndex;
            public IntPtr File;
            public int MaxFile;
            public string FileTitle;
            public int MaxFileTitle;
            public string InitialDir;
            public string Title;
            public int Flags;
            public short FileOffset;
            public short FileExtension;
            public string DefExt;
            public IntPtr CustData;
            public IntPtr Hook;
            public string TemplateName;
            public IntPtr Reserved;
            public int ReservedInt;
            public int FlagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, EntryPoint = "GetOpenFileNameW")]
        private static extern bool GetOpenFileName(ref OpenFileName dialog);

        [DllImport("user32.dll")]
        private static extern IntPtr GetActiveWindow();

        private const int PathChars = 1024;
        private const int FileMustExist = 0x1000, PathMustExist = 0x800, NoChangeDir = 0x8, Explorer = 0x80000;

        private static string WindowsOpenDialog()
        {
            IntPtr buffer = Marshal.AllocHGlobal(PathChars * 2);
            try
            {
                Marshal.WriteInt16(buffer, 0, 0); // an empty start name
                var dialog = new OpenFileName
                {
                    StructSize = Marshal.SizeOf(typeof(OpenFileName)),
                    Owner = GetActiveWindow(),
                    Filter = "Images\0*.png;*.jpg;*.jpeg\0\0",
                    FilterIndex = 1,
                    File = buffer,
                    MaxFile = PathChars,
                    Title = "Choose a profile picture",
                    // NoChangeDir: the dialog must not move the game's working folder.
                    Flags = FileMustExist | PathMustExist | NoChangeDir | Explorer,
                };
                return GetOpenFileName(ref dialog) ? Marshal.PtrToStringUni(buffer) : null;
            }
            catch (Exception e)
            {
                Debug.LogWarning("The file dialog could not open: " + e.Message);
                return null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
#endif
    }
}
