using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;

namespace RecScreen {
    internal static class EmbeddedEngine {
        const string Library="ScreenRecorderLib.dll";
        const string License="ScreenRecorderLib.LICENSE.txt";

        // The native part of the C++/CLI assembly requires a file. Only the recording
        // worker needs it, and separate versions must be able to run side by side.
        internal static void Load() {
            var app=Assembly.GetExecutingAssembly();
            using(var dll=app.GetManifestResourceStream(Library))
            using(var license=app.GetManifestResourceStream(License)) {
                string hash=Digest(dll);
                string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    App.Profile,"runtime",hash);
                Directory.CreateDirectory(folder);
                Cache(license,Path.Combine(folder,License),Digest(license));
                string path=Path.Combine(folder,Library);
                Cache(dll,path,hash);
                using(var verified=File.Open(path,FileMode.Open,FileAccess.Read,FileShare.Read)) {
                    if(Digest(verified)!=hash) throw new InvalidDataException("录制引擎校验失败。");
                    var engine=Assembly.LoadFrom(path);
                    AppDomain.CurrentDomain.AssemblyResolve+=delegate(object sender,ResolveEventArgs args) {
                        return args.Name==engine.FullName ? engine : null;
                    };
                }
            }
        }

        static string Digest(Stream stream) {
            using(var sha=SHA256.Create()) {
                stream.Position=0;
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-","");
            }
        }

        static bool Matches(string path,long size,string hash) {
            if(!File.Exists(path)) return false;
            using(var current=File.OpenRead(path))
                return current.Length==size && Digest(current)==hash;
        }

        static void Cache(Stream source,string path,string hash) {
            if(Matches(path,source.Length,hash)) return;
            string pending=path+"."+Guid.NewGuid().ToString("N")+".tmp";
            try {
                using(var output=new FileStream(pending,FileMode.CreateNew,FileAccess.Write,FileShare.None)) {
                    source.Position=0;
                    source.CopyTo(output);
                }
                if(File.Exists(path)) File.Replace(pending,path,null);
                else File.Move(pending,path);
            } catch(IOException) {
                // A concurrent first launch may have published the same file.
                if(!Matches(path,source.Length,hash)) throw;
            } finally {
                if(File.Exists(pending)) File.Delete(pending);
            }
        }
    }
}
