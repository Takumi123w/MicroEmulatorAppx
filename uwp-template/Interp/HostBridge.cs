// The library classes that interpreted code can use: a small hand-written subset of java.lang
// (Object, String, StringBuilder, System.arraycopy, Throwable family). Port of the host side of Interp.java,
// without reflection: each supported method is written out here. javax.microedition is bridged separately.
using System;
using System.Collections.Generic;
using System.Text;
using MicroEmu.Lcdui;

namespace MicroEmu.Interp
{
    // java.lang.StringBuilder: a wrapper so it can be told apart from other host objects.
    public sealed class JStringBuilder
    {
        public readonly StringBuilder Sb = new StringBuilder();
    }

    public static class HostBridge
    {
        private static readonly Dictionary<string, string> ThrowableParent = new Dictionary<string, string>
        {
            { "java/lang/Throwable", "java/lang/Object" },
            { "java/lang/Exception", "java/lang/Throwable" },
            { "java/lang/Error", "java/lang/Throwable" },
            { "java/lang/LinkageError", "java/lang/Error" },
            { "java/lang/IncompatibleClassChangeError", "java/lang/LinkageError" },
            { "java/lang/NoSuchMethodError", "java/lang/IncompatibleClassChangeError" },
            { "java/lang/RuntimeException", "java/lang/Exception" },
            { "java/lang/NullPointerException", "java/lang/RuntimeException" },
            { "java/lang/ArithmeticException", "java/lang/RuntimeException" },
            { "java/lang/ClassCastException", "java/lang/RuntimeException" },
            { "java/lang/IndexOutOfBoundsException", "java/lang/RuntimeException" },
            { "java/lang/ArrayIndexOutOfBoundsException", "java/lang/IndexOutOfBoundsException" },
            { "java/lang/NegativeArraySizeException", "java/lang/RuntimeException" },
            { "java/lang/IllegalArgumentException", "java/lang/RuntimeException" },
            { "java/lang/IllegalStateException", "java/lang/RuntimeException" },
            { "java/lang/UnsupportedOperationException", "java/lang/RuntimeException" },
            { "java/lang/NumberFormatException", "java/lang/IllegalArgumentException" },
            { "java/lang/StringIndexOutOfBoundsException", "java/lang/IndexOutOfBoundsException" },
            { "java/lang/ArrayStoreException", "java/lang/RuntimeException" },
            { "java/lang/IllegalMonitorStateException", "java/lang/RuntimeException" },
            { "java/lang/SecurityException", "java/lang/RuntimeException" },
            { "java/lang/InterruptedException", "java/lang/Exception" },
            { "java/lang/ClassNotFoundException", "java/lang/Exception" },
            { "java/lang/VirtualMachineError", "java/lang/Error" },
            { "java/lang/OutOfMemoryError", "java/lang/VirtualMachineError" },
            { "java/lang/StackOverflowError", "java/lang/VirtualMachineError" },
            { "java/io/IOException", "java/lang/Exception" },
            { "java/io/EOFException", "java/io/IOException" },
            { "java/io/UTFDataFormatException", "java/io/IOException" },
            { "javax/microedition/io/ConnectionNotFoundException", "java/io/IOException" },
            { "javax/microedition/rms/RecordStoreException", "java/lang/Exception" },
            { "javax/microedition/rms/RecordStoreNotFoundException", "javax/microedition/rms/RecordStoreException" },
            { "javax/microedition/rms/RecordStoreNotOpenException", "javax/microedition/rms/RecordStoreException" },
            { "javax/microedition/rms/RecordStoreFullException", "javax/microedition/rms/RecordStoreException" },
            { "javax/microedition/rms/InvalidRecordIDException", "javax/microedition/rms/RecordStoreException" },
            { "javax/microedition/media/MediaException", "java/lang/Exception" },
        };

        // javax.microedition superclasses that interpreted code extends or tests against.
        private static readonly Dictionary<string, string> JavaxParent = new Dictionary<string, string>
        {
            { "javax/microedition/midlet/MIDlet", "java/lang/Object" },
            { "javax/microedition/lcdui/Displayable", "java/lang/Object" },
            { "javax/microedition/lcdui/Canvas", "javax/microedition/lcdui/Displayable" },
            { "javax/microedition/lcdui/game/GameCanvas", "javax/microedition/lcdui/Canvas" },
            { "java/lang/Thread", "java/lang/Object" },
        };

        public static bool IsThrowableName(string cn)
        {
            return cn == "java/lang/Throwable" || ThrowableParent.ContainsKey(cn);
        }

        // True when library class `cn` is `target` or one of its supertypes.
        public static bool LibraryIsA(string cn, string target)
        {
            for (string k = cn; k != null; )
            {
                if (k == target) return true;
                string parent;
                if (ThrowableParent.TryGetValue(k, out parent) || JavaxParent.TryGetValue(k, out parent)) { k = parent; continue; }
                return false;
            }
            return false;
        }

        public static object GetStaticField(string owner, string name)
        {
            if (owner.StartsWith("javax/", StringComparison.Ordinal)) return Javax.GetStatic(owner, name);
            object v = Libraries.GetStaticField(owner, name);
            if (!ReferenceEquals(v, Libraries.Unhandled)) return v;
            throw new MissingFieldException(owner + "." + name + " is not supported yet");
        }

        public static object InvokeStatic(Vm vm, string owner, string name, string desc, object[] args)
        {
            if (owner.StartsWith("javax/", StringComparison.Ordinal)) return Javax.InvokeStatic(vm, owner, name, desc, args);
            string key = owner + "." + name + desc;
            if (key == "java/lang/System.arraycopy(Ljava/lang/Object;ILjava/lang/Object;II)V")
            {
                var src = (Array)args[0];
                var dst = (Array)args[2];
                if (src == null || dst == null) throw new NullReferenceException("arraycopy");
                int sp = Vm.AsInt(args[1]), dp = Vm.AsInt(args[3]), n = Vm.AsInt(args[4]);
                if (sp < 0 || dp < 0 || n < 0 || sp > src.Length - n || dp > dst.Length - n)
                    throw new HostJavaException("java/lang/ArrayIndexOutOfBoundsException", "arraycopy: length " + n + " out of bounds");
                Array.Copy(src, sp, dst, dp, n);
                return null;
            }
            object result;
            if (Libraries.TryInvokeStatic(owner, name, desc, args, out result)) return result;
            throw new MissingMethodException(key + " is not supported yet");
        }

        // `new` of a library class, then its <init> (called once the Uninit placeholder is replaced).
        public static object NewLibrary(Vm vm, string cls, string desc, object[] args)
        {
            Vm.NormalizeArgs(desc, args);
            if (cls.StartsWith("javax/microedition/lcdui/", StringComparison.Ordinal))
                return Javax.NewLcdui(vm, cls, desc, args);
            object lib = Libraries.New(vm, cls, desc, args);
            if (lib != null) return lib;
            if (cls == "java/lang/Object") return new object();
            if (cls == "java/lang/StringBuilder")
            {
                var sb = new JStringBuilder();
                if (desc == "(Ljava/lang/String;)V") sb.Sb.Append((string)args[0]);
                return sb;
            }
            if (IsThrowableName(cls))
            {
                string msg = desc == "(Ljava/lang/String;)V" ? (string)args[0] : null;
                return new JThrowable(cls, msg);
            }
            if (M3g.IsM3g(cls)) return M3g.New(cls);
            throw new NotSupportedException("library class not supported yet: " + cls.Replace('/', '.'));
        }

        // invokespecial <init> on an interpreted object whose superclass is a library class.
        public static void InitLibrarySuper(Vm vm, JObject jo, string owner, string desc, object[] args)
        {
            if (owner == "java/lang/Object") return;
            if (owner == "javax/microedition/lcdui/Canvas" || owner == "javax/microedition/lcdui/game/GameCanvas")
            {
                jo.Host = new InterpCanvas(vm, jo, owner == "javax/microedition/lcdui/game/GameCanvas");
                return;
            }
            if (owner == "javax/microedition/midlet/MIDlet")
            {
                jo.Host = new MidletState();
                return;
            }
            Libraries.InitSuper(vm, jo, owner, desc, args);
            if (jo.Host != null) return;
            if (IsThrowableName(owner))
            {
                jo.Fields[Vm.FieldKey("detailMessage", "Ljava/lang/String;")] = desc == "(Ljava/lang/String;)V" ? args[0] : null;
            }
        }

        // The library class an interpreted class ultimately extends (e.g. java/lang/RuntimeException), or null.
        public static string LibrarySuper(JClass c)
        {
            var k = c;
            while (k.Super != null) k = k.Super;
            return k.SuperName;
        }

        public static object InvokeVirtualOnObject(Vm vm, JObject jo, string owner, string name, string desc, object[] args)
        {
            if (jo.Host != null)
            {
                if (Javax.IsHost(jo.Host)) return Javax.InvokeOnHost(vm, jo.Host, owner, name, desc, args);
                object r;
                if (Libraries.TryInvokeVirtual(jo.Host, owner, name, desc, args, out r)) return r;
                throw new MissingMethodException(owner + "." + name + desc + " on host " + jo.Host.GetType().Name);
            }
            if (name == "getMessage" && desc == "()Ljava/lang/String;" && IsThrowableName(LibrarySuper(jo.Cls)))
            {
                object msg;
                jo.Fields.TryGetValue(Vm.FieldKey("detailMessage", "Ljava/lang/String;"), out msg);
                return msg;
            }
            // java.lang.Object's own methods, for classes that do not override them.
            switch (name + desc)
            {
                case "toString()Ljava/lang/String;":
                    return jo.Cls.Name.Replace('/', '.') + "@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(jo).ToString("x");
                case "hashCode()I":
                    return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(jo);
                case "equals(Ljava/lang/Object;)Z":
                    return ReferenceEquals(jo, args[0]) ? 1 : 0;
            }
            throw new MissingMethodException(owner + "." + name + desc + " on " + jo.Cls.Name);
        }

        // Internal (slash) name of the runtime class of any value.
        public static string RuntimeClassName(object o)
        {
            var jo = o as JObject;
            if (jo != null) return jo.Cls.Name;
            if (o is string) return "java/lang/String";
            if (o is int) return "java/lang/Integer";
            if (o is long) return "java/lang/Long";
            if (o is double) return "java/lang/Double";
            if (o is float) return "java/lang/Float";
            if (o is short) return "java/lang/Short";
            if (o is sbyte || o is byte) return "java/lang/Byte";
            if (o is JStringBuilder) return "java/lang/StringBuffer";
            if (o is JThread) return "java/lang/Thread";
            var jt = o as JThrowable;
            if (jt != null) return jt.ClassName;
            if (o is char[]) return "[C";
            if (o is byte[]) return "[B";
            if (o is int[]) return "[I";
            if (o is object[]) return "[Ljava/lang/Object;";
            return "java/lang/Object";
        }

        public static object InvokeVirtual(Vm vm, object recv, string owner, string name, string desc, object[] args)
        {
            if (recv is JM3GObject) return M3g.DefaultReturn(desc);
            var cls = recv as JClassObj;
            if (cls != null)
            {
                switch (name + desc)
                {
                    case "getName()Ljava/lang/String;": return cls.DottedName;
                    case "toString()Ljava/lang/String;": return (cls.IsInterface ? "interface " : "class ") + cls.DottedName;
                    case "hashCode()I": return JavaFormat.StringHash(cls.DottedName);
                    case "equals(Ljava/lang/Object;)Z": return ReferenceEquals(recv, args[0]) || (args[0] is JClassObj && ((JClassObj)args[0]).Name == cls.Name) ? 1 : 0;
                    case "getSimpleName()Ljava/lang/String;":
                    {
                        string dotted = cls.DottedName;
                        int dot = dotted.LastIndexOf('.');
                        return dot < 0 ? dotted : dotted.Substring(dot + 1);
                    }
                    case "getResourceAsStream(Ljava/lang/String;)Ljava/io/InputStream;":
                    {
                        string name2 = (string)args[0];
                        byte[] data = MicroEmu.Lcdui.Image.ResourceLoader != null
                            ? MicroEmu.Lcdui.Image.ResourceLoader(name2) : null;
                        if (data == null && name2 != null && name2.StartsWith("/", StringComparison.Ordinal))
                            data = MicroEmu.Lcdui.Image.ResourceLoader(name2.Substring(1));
                        return data == null ? null : (object)new System.IO.MemoryStream(data, false);
                    }
                    case "getResource(Ljava/lang/String;)Ljava/net/URL;": return null;
                }
                throw new MissingMethodException("java/lang/Class." + name + desc);
            }
            if (Javax.IsHost(recv)) return Javax.InvokeOnHost(vm, recv, owner, name, desc, args);
            var s = recv as string;
            if (s != null)
            {
                switch (name + desc)
                {
                    case "length()I": return s.Length;
                    case "charAt(I)C":
                        {
                            int ci = Vm.AsInt(args[0]);
                            if (ci < 0 || ci >= s.Length) throw new HostJavaException("java/lang/StringIndexOutOfBoundsException", "index " + ci + ", length " + s.Length);
                            return (int)s[ci];
                        }
                    case "equals(Ljava/lang/Object;)Z": return (args[0] is string && (string)args[0] == s) ? 1 : 0;
                    case "hashCode()I": return JavaFormat.StringHash(s);
                    case "toString()Ljava/lang/String;": return s;
                    case "toCharArray()[C": return s.ToCharArray();
                }
                object sr;
                if (Libraries.TryString(s, name, desc, args, out sr)) return sr;
                throw new MissingMethodException("String." + name + desc);
            }

            var sb = recv as JStringBuilder;
            if (sb != null)
            {
                switch (name)
                {
                    case "append":
                        AppendTo(sb, desc, args[0]);
                        return sb;
                    case "toString":
                        return sb.Sb.ToString();
                    case "length":
                        return sb.Sb.Length;
                }
                throw new MissingMethodException("StringBuilder." + name + desc);
            }

            var jt = recv as JThrowable;
            if (jt != null)
            {
                if (name == "getMessage") return jt.Message;
                if (name == "toString") return jt.ClassName.Replace('/', '.') + (jt.Message != null ? ": " + jt.Message : "");
                throw new MissingMethodException(jt.ClassName + "." + name + desc);
            }

            if (recv.GetType() == typeof(object))
            {
                switch (name + desc)
                {
                    case "hashCode()I": return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv);
                    case "equals(Ljava/lang/Object;)Z": return ReferenceEquals(recv, args[0]) ? 1 : 0;
                    case "toString()Ljava/lang/String;":
                        return "java.lang.Object@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv).ToString("x");
                    default: return false;
                }
            }
            object result;
            if (Libraries.TryInvokeVirtual(recv, owner, name, desc, args, out result)) return result;
            throw new MissingMethodException(owner + "." + name + desc);
        }

        private static void AppendTo(JStringBuilder sb, string desc, object v)
        {
            // StringBuffer overrides append() with a covariant return type, so javac emits
            // (...)Ljava/lang/StringBuffer; while StringBuilder uses ...StringBuilder;.
            desc = desc.Replace("Ljava/lang/StringBuffer;", "Ljava/lang/StringBuilder;");
            switch (desc)
            {
                case "(Ljava/lang/String;)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((string)v ?? "null"); return;
                case "(I)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Vm.AsInt(v)); return;
                case "(J)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((long)v); return;
                case "(C)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((char)Vm.AsInt(v)); return;
                case "(Z)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Vm.AsInt(v) != 0 ? "true" : "false"); return;
                case "(Ljava/lang/Object;)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Libraries.Str(v)); return;
                case "(D)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(JavaFormat.Double(Convert.ToDouble(v))); return;
                case "(F)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(JavaFormat.Float(Convert.ToSingle(v))); return;
                case "([C)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((char[])v); return;
            }
            throw new MissingMethodException("StringBuilder.append" + desc);
        }

        public static bool IsHostInstance(object o, string cn)
        {
            if (o is string) return cn == "java/lang/String" || cn == "java/lang/CharSequence" || cn == "java/lang/Comparable";
            if (o is JStringBuilder) return cn == "java/lang/StringBuilder" || cn == "java/lang/CharSequence" || cn == "java/lang/StringBuffer";
            if (o is JRuntime) return cn == "java/lang/Runtime" || cn == "java/lang/Object";
            if (o is JPrintStream) return cn == "java/io/PrintStream" || cn == "java/io/OutputStream" || cn == "java/lang/Object";
            if (o is JM3GObject) return M3g.IsM3g(cn) || cn == "java/lang/Object";
            var jt = o as JThrowable;
            if (jt != null) return LibraryIsA(jt.ClassName, cn);
            if (o is JGraphics) return cn == "javax/microedition/lcdui/Graphics";
            if (o is MicroEmu.Lcdui.Image) return cn == "javax/microedition/lcdui/Image";
            if (o is Command) return cn == "javax/microedition/lcdui/Command";
            if (o is StringItem) return cn == "javax/microedition/lcdui/StringItem" || cn == "javax/microedition/lcdui/Item";
            if (o is Item) return cn == "javax/microedition/lcdui/Item";
            if (o is Form) return cn == "javax/microedition/lcdui/Form" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is MicroEmu.Lcdui.List) return cn == "javax/microedition/lcdui/List" || cn == "javax/microedition/lcdui/Choice" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is TextBox) return cn == "javax/microedition/lcdui/TextBox" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is Alert) return cn == "javax/microedition/lcdui/Alert" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is Displayable) return cn == "javax/microedition/lcdui/Displayable";
            if (o is JRecordStore) return cn == "javax/microedition/rms/RecordStore";
            if (o is JRecordEnumeration) return cn == "javax/microedition/rms/RecordEnumeration";
            if (o is JVector) return cn == "java/util/Vector" || cn == "java/util/List" || cn == "java/util/Collection";
            if (o is JRandom) return cn == "java/util/Random";
            if (o is JHashtable) return cn == "java/util/Hashtable" || cn == "java/util/Map";
            if (o is JThread) return cn == "java/lang/Thread" || cn == "java/lang/Runnable";
            if (o is JInteger) return cn == "java/lang/Integer" || cn == "java/lang/Number";
            if (o is JBoxed) return cn == ((JBoxed)o).ClassName || cn == "java/lang/Number";
            if (o is int) return cn == "java/lang/Integer" || cn == "java/lang/Number";
            if (o is long) return cn == "java/lang/Long" || cn == "java/lang/Number";
            if (o is double) return cn == "java/lang/Double" || cn == "java/lang/Number";
            if (o is float) return cn == "java/lang/Float" || cn == "java/lang/Number";
            if (o is byte[]) return cn == "[B";
            if (o is int[]) return cn == "[I";
            if (o is object[]) return cn == "[Ljava/lang/Object;";
            return false;
        }
    }
}
