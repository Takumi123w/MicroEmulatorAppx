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
            { "java/lang/AssertionError", "java/lang/Error" },
            { "java/lang/LinkageError", "java/lang/Error" },
            { "java/lang/NoClassDefFoundError", "java/lang/LinkageError" },
            { "java/lang/ExceptionInInitializerError", "java/lang/LinkageError" },
            { "java/lang/IncompatibleClassChangeError", "java/lang/LinkageError" },
            { "java/lang/NoSuchMethodError", "java/lang/IncompatibleClassChangeError" },
            { "java/lang/NoSuchFieldError", "java/lang/IncompatibleClassChangeError" },
            { "java/lang/AbstractMethodError", "java/lang/IncompatibleClassChangeError" },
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
            { "java/lang/EnumConstantNotPresentException", "java/lang/RuntimeException" },
            { "java/lang/TypeNotPresentException", "java/lang/RuntimeException" },
            { "java/util/ConcurrentModificationException", "java/lang/RuntimeException" },
            { "java/lang/InterruptedException", "java/lang/Exception" },
            { "java/lang/ClassNotFoundException", "java/lang/Exception" },
            { "java/lang/InstantiationException", "java/lang/Exception" },
            { "java/lang/IllegalAccessException", "java/lang/Exception" },
            { "java/lang/CloneNotSupportedException", "java/lang/Exception" },
            { "java/lang/VirtualMachineError", "java/lang/Error" },
            { "java/lang/OutOfMemoryError", "java/lang/VirtualMachineError" },
            { "java/lang/StackOverflowError", "java/lang/VirtualMachineError" },
            { "java/io/IOException", "java/lang/Exception" },
            { "java/io/EOFException", "java/io/IOException" },
            { "java/io/UTFDataFormatException", "java/io/IOException" },
            { "java/io/UnsupportedEncodingException", "java/io/IOException" },
            { "java/io/FileNotFoundException", "java/io/IOException" },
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
            { "com/nokia/mid/ui/FullCanvas", "javax/microedition/lcdui/Canvas" },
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
                if (M3g.IsM3g(k)) return M3g.ClassIsA(k, target);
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
            if (owner.StartsWith("javax/", StringComparison.Ordinal) || owner.StartsWith("com/nokia/", StringComparison.Ordinal))
                return Javax.InvokeStatic(vm, owner, name, desc, args);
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
                else if (desc == "(Ljava/lang/CharSequence;)V") sb.Sb.Append(args[0] == null ? "null" : Libraries.Str(args[0]));
                else if (desc == "(I)V") sb.Sb.EnsureCapacity(Vm.AsInt(args[0]));
                return sb;
            }
            if (IsThrowableName(cls))
            {
                string msg = null;
                object cause = null;
                if (desc == "(Ljava/lang/String;)V") msg = (string)args[0];
                else if (desc == "(Ljava/lang/Throwable;)V") { cause = args[0]; msg = cause != null ? Libraries.Str(cause) : null; }
                else if (desc == "(Ljava/lang/String;Ljava/lang/Throwable;)V") { msg = (string)args[0]; cause = args[1]; }
                return new JThrowable(cls, msg, cause);
            }
            if (M3g.IsM3g(cls)) return M3g.New(cls, desc, args);
            throw new NotSupportedException("library class not supported yet: " + cls.Replace('/', '.'));
        }

        // invokespecial <init> on an interpreted object whose superclass is a library class.
        public static void InitLibrarySuper(Vm vm, JObject jo, string owner, string desc, object[] args)
        {
            if (owner == "java/lang/Object") return;
            if (owner == "javax/microedition/lcdui/Canvas" || owner == "javax/microedition/lcdui/game/GameCanvas" || owner == "com/nokia/mid/ui/FullCanvas")
            {
                var ic = new InterpCanvas(vm, jo, owner == "javax/microedition/lcdui/game/GameCanvas");
                if (owner == "com/nokia/mid/ui/FullCanvas") ic.SetFullScreenMode(true);
                jo.Host = ic;
                return;
            }
            if (owner.StartsWith("javax/microedition/lcdui/", StringComparison.Ordinal))
            {
                jo.Host = Javax.NewLcdui(vm, owner, desc, args);
                var disp = jo.Host as MicroEmu.Lcdui.Displayable;
                if (disp != null) disp.JavaWrapper = jo;
                var item = jo.Host as MicroEmu.Lcdui.Item;
                if (item != null) item.JavaWrapper = jo;
                return;
            }
            // Interpreted subclasses of JSR-184 classes (e.g. a VertexArray subclass) need a native M3G peer
            // so that super calls such as cc.set(II[B)V are answered by the emulator.
            if (M3g.IsM3g(owner))
            {
                jo.Host = M3g.New(owner, desc, args);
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
                jo.SetField(Vm.FieldKey("detailMessage", "Ljava/lang/String;"), desc == "(Ljava/lang/String;)V" ? args[0] : null);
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
                var m3gHost = jo.Host as JM3GObject;
                if (m3gHost != null) return M3g.InvokeVirtual(vm, m3gHost, name, desc, args);
                if (Javax.IsHost(jo.Host))
                {
                    // Javax hosts (MIDlet, Canvas, ...) do not answer java.lang.Object methods, so answer them here.
                    object hostObjectResult;
                    if (TryObjectMethod(jo, name + desc, args, out hostObjectResult)) return hostObjectResult;
                    return Javax.InvokeOnHost(vm, jo.Host, owner, name, desc, args);
                }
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
            // Throwable methods on an interpreted exception (e.g. a runtime IOException) whose library base is native.
            if (IsThrowableName(LibrarySuper(jo.Cls)))
            {
                object detail;
                jo.Fields.TryGetValue(Vm.FieldKey("detailMessage", "Ljava/lang/String;"), out detail);
                switch (name + desc)
                {
                    case "getLocalizedMessage()Ljava/lang/String;": return detail;
                    case "fillInStackTrace()Ljava/lang/Throwable;": return jo;
                    case "printStackTrace()V":
                    {
                        string line = jo.Cls.Name.Replace('/', '.') + (detail != null ? ": " + detail : "");
                        System.Diagnostics.Debug.WriteLine(line);
                        Libraries.LogLine(line);
                        return null;
                    }
                }
            }
            // java.lang.Object's own methods, for classes that do not override them.
            object objectResult;
            if (TryObjectMethod(jo, name + desc, args, out objectResult)) return objectResult;
            throw new MissingMethodException(owner + "." + name + desc + " on " + jo.Cls.Name);
        }

        // java.lang.Object's toString/hashCode/equals for an interpreted object.
        private static bool TryObjectMethod(JObject jo, string key, object[] args, out object result)
        {
            result = null;
            switch (key)
            {
                case "toString()Ljava/lang/String;":
                    result = jo.Cls.Name.Replace('/', '.') + "@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(jo).ToString("x");
                    return true;
                case "hashCode()I":
                    result = System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(jo);
                    return true;
                case "equals(Ljava/lang/Object;)Z":
                    result = ReferenceEquals(jo, args[0]) ? 1 : 0;
                    return true;
            }
            return false;
        }

        // Internal (slash) name of the runtime class of any value.
        public static string RuntimeClassName(object o)
        {
            var jo = o as JObject;
            if (jo != null) return jo.Cls.Name;
            if (o is string) return "java/lang/String";
            if (o is int) return "java/lang/Integer";
            // new Integer(..) / Integer.valueOf(..) and the other library wrappers are JInteger / JBoxed objects.
            // Without these, getClass() reports java/lang/Object and the game's Integer/String checks fail.
            if (o is JInteger) return "java/lang/Integer";
            if (o is JBoxed) return "java/lang/" + ((JBoxed)o).Kind;
            if (o is long) return "java/lang/Long";
            if (o is double) return "java/lang/Double";
            if (o is float) return "java/lang/Float";
            if (o is short) return "java/lang/Short";
            if (o is sbyte || o is byte) return "java/lang/Byte";
            if (o is JStringBuilder) return "java/lang/StringBuffer";
            if (o is JDate) return "java/util/Date";
            if (o is JCalendar) return "java/util/Calendar";
            if (o is JTimeZone) return "java/util/TimeZone";
            if (o is JStringTokenizer) return "java/util/StringTokenizer";
            if (o is JProperties) return "java/util/Properties";
            if (o is JThread) return "java/lang/Thread";
            if (o is JDisplay) return "javax/microedition/lcdui/Display";
            if (o is JM3GObject) return ((JM3GObject)o).ClassName;
            if (o is JGraphics) return "javax/microedition/lcdui/Graphics";
            if (o is JDirectGraphics) return "com/nokia/mid/ui/DirectGraphics";
            if (o is MicroEmu.Lcdui.Image) return "javax/microedition/lcdui/Image";
            if (o is MicroEmu.Lcdui.Font) return "javax/microedition/lcdui/Font";
            if (o is MicroEmu.Lcdui.Ticker) return "javax/microedition/lcdui/Ticker";
            if (o is Command) return "javax/microedition/lcdui/Command";
            if (o is Form) return "javax/microedition/lcdui/Form";
            if (o is MicroEmu.Lcdui.List) return "javax/microedition/lcdui/List";
            if (o is TextBox) return "javax/microedition/lcdui/TextBox";
            if (o is Alert) return "javax/microedition/lcdui/Alert";
            if (o is ChoiceGroup) return "javax/microedition/lcdui/ChoiceGroup";
            if (o is Gauge) return "javax/microedition/lcdui/Gauge";
            if (o is DateField) return "javax/microedition/lcdui/DateField";
            if (o is ImageItem) return "javax/microedition/lcdui/ImageItem";
            if (o is TextField) return "javax/microedition/lcdui/TextField";
            if (o is Spacer) return "javax/microedition/lcdui/Spacer";
            if (o is StringItem) return "javax/microedition/lcdui/StringItem";
            if (o is Item) return "javax/microedition/lcdui/Item";
            if (o is AlertType) return "javax/microedition/lcdui/AlertType";
            var jt = o as JThrowable;
            if (jt != null) return jt.ClassName;
            if (o is char[]) return "[C";
            if (o is byte[]) return "[B";
            if (o is short[]) return "[S";
            if (o is int[]) return "[I";
            if (o is long[]) return "[J";
            if (o is float[]) return "[F";
            if (o is double[]) return "[D";
            if (o is object[]) return "[Ljava/lang/Object;";
            if (o is JLambda) return ((JLambda)o).InterfaceName;
            return "java/lang/Object";
        }

        public static object InvokeVirtual(Vm vm, object recv, string owner, string name, string desc, object[] args)
        {
            if (recv is JDirectGraphics) return Javax.InvokeDirectGraphics((JDirectGraphics)recv, name, desc, args);
            if (recv is JM3GObject) return M3g.InvokeVirtual(vm, (JM3GObject)recv, name, desc, args);
            var cls = recv as JClassObj;
            if (cls != null)
            {
                switch (name + desc)
                {
                    case "getName()Ljava/lang/String;": return cls.DottedName;
                    case "toString()Ljava/lang/String;":
                    {
                        var jc = vm != null ? vm.Classes.Get(cls.Name) : null;
                        bool isIf = cls.IsInterface || (jc != null && jc.IsInterface);
                        return (isIf ? "interface " : "class ") + cls.DottedName;
                    }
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
                        if (data == null) Vm.Log("[Res] Resource not found: " + name2);
                        return data == null ? null : (object)new System.IO.MemoryStream(data, false);
                    }
                    case "getResource(Ljava/lang/String;)Ljava/net/URL;": return null;
                    case "isInterface()Z":
                    {
                        var jc = vm != null ? vm.Classes.Get(cls.Name) : null;
                        return (cls.IsInterface || (jc != null && jc.IsInterface)) ? 1 : 0;
                    }
                    case "isArray()Z": return cls.Name.StartsWith("[", StringComparison.Ordinal) ? 1 : 0;
                    case "isInstance(Ljava/lang/Object;)Z": return args[0] != null && vm.IsInstance(args[0], cls.Name) ? 1 : 0;
                    case "getSuperclass()Ljava/lang/Class;":
                    {
                        var jc = vm.Classes.Get(cls.Name);
                        if (cls.IsInterface || (jc != null && jc.IsInterface) || cls.Name == "java/lang/Object") return null;
                        if (jc != null && jc.SuperName != null)
                        {
                            var sup = vm.Classes.Get(jc.SuperName);
                            return JClassObj.Of(jc.SuperName, sup != null && sup.IsInterface);
                        }
                        string parent;
                        if (ThrowableParent.TryGetValue(cls.Name, out parent) || JavaxParent.TryGetValue(cls.Name, out parent))
                            return JClassObj.Of(parent);
                        return JClassObj.Of("java/lang/Object");
                    }
                    case "isAssignableFrom(Ljava/lang/Class;)Z":
                    {
                        var other = args[0] as JClassObj;
                        if (other == null) throw new NullReferenceException("isAssignableFrom");
                        if (cls.Name == "java/lang/Object" || other.Name == cls.Name) return 1;
                        var oc = vm.Classes.Get(other.Name);
                        if (oc != null) return vm.IsSubclassName(oc, cls.Name) ? 1 : 0;
                        return LibraryIsA(other.Name, cls.Name) ? 1 : 0;
                    }
                    case "newInstance()Ljava/lang/Object;":
                    {
                        var jc = vm.Classes.Get(cls.Name);
                        if (jc != null) return vm.NewInstance(cls.Name, "()V");
                        return NewLibrary(vm, cls.Name, "()V", new object[0]);
                    }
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
                return InvokeStringBuilder(sb, name, desc, args);
            }

            if (recv is Array)
            {
                switch (name + desc)
                {
                    case "clone()Ljava/lang/Object;": return ((Array)recv).Clone();
                    case "hashCode()I": return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv);
                    case "equals(Ljava/lang/Object;)Z": return ReferenceEquals(recv, args[0]) ? 1 : 0;
                    case "toString()Ljava/lang/String;": return RuntimeClassName(recv) + "@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv).ToString("x");
                }
            }

            var lam = recv as JLambda;
            if (lam != null)
            {
                switch (name + desc)
                {
                    case "hashCode()I": return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv);
                    case "equals(Ljava/lang/Object;)Z": return ReferenceEquals(recv, args[0]) ? 1 : 0;
                    case "toString()Ljava/lang/String;": return lam.InterfaceName.Replace('/', '.') + "$$Lambda@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv).ToString("x");
                }
            }

            var jt = recv as JThrowable;
            if (jt != null)
            {
                switch (name)
                {
                    case "getMessage":
                    case "getLocalizedMessage": return jt.Message;
                    case "getCause": return jt.Cause;
                    case "initCause": jt.Cause = args[0]; return jt;
                    case "toString": return jt.ClassName.Replace('/', '.') + (jt.Message != null ? ": " + jt.Message : "");
                    case "printStackTrace":
                    {
                        string msg = jt.ClassName.Replace('/', '.') + (jt.Message != null ? ": " + jt.Message : "");
                        System.Diagnostics.Debug.WriteLine(msg);
                        Libraries.LogLine(msg);
                        return null;
                    }
                    case "fillInStackTrace": return recv;
                }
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
            switch (name + desc)
            {
                case "hashCode()I": return System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv);
                case "equals(Ljava/lang/Object;)Z": return ReferenceEquals(recv, args[0]) ? 1 : 0;
                case "toString()Ljava/lang/String;":
                    return RuntimeClassName(recv).Replace('/', '.') + "@" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(recv).ToString("x");
            }
            throw new MissingMethodException(owner + "." + name + desc);
        }

        private static object InvokeStringBuilder(JStringBuilder sb, string name, string desc, object[] args)
        {
            switch (name)
            {
                case "append":
                    AppendTo(sb, desc, args);
                    return sb;
                case "insert":
                    InsertTo(sb, desc, args);
                    return sb;
                case "delete":
                {
                    int start = Vm.AsInt(args[0]), end = Math.Min(Vm.AsInt(args[1]), sb.Sb.Length);
                    if (start < 0 || start > end) throw new HostJavaException("java/lang/StringIndexOutOfBoundsException", "start " + start);
                    sb.Sb.Remove(start, end - start);
                    return sb;
                }
                case "deleteCharAt":
                {
                    int idx = Vm.AsInt(args[0]);
                    if (idx < 0 || idx >= sb.Sb.Length) throw new HostJavaException("java/lang/StringIndexOutOfBoundsException", "index " + idx);
                    sb.Sb.Remove(idx, 1);
                    return sb;
                }
                case "replace":
                {
                    int start = Vm.AsInt(args[0]), end = Math.Min(Vm.AsInt(args[1]), sb.Sb.Length);
                    if (start < 0 || start > end) throw new HostJavaException("java/lang/StringIndexOutOfBoundsException", "start " + start);
                    sb.Sb.Remove(start, end - start);
                    sb.Sb.Insert(start, (string)args[2]);
                    return sb;
                }
                case "reverse":
                {
                    char[] arr = sb.Sb.ToString().ToCharArray();
                    Array.Reverse(arr);
                    sb.Sb.Clear();
                    sb.Sb.Append(arr);
                    return sb;
                }
                case "toString":
                    return sb.Sb.ToString();
                case "length":
                    return sb.Sb.Length;
                case "capacity":
                    return sb.Sb.Capacity;
                case "ensureCapacity":
                    sb.Sb.EnsureCapacity(Vm.AsInt(args[0]));
                    return null;
                case "setLength":
                    sb.Sb.Length = Vm.AsInt(args[0]);
                    return null;
                case "charAt":
                    return (int)sb.Sb[Vm.AsInt(args[0])];
                case "setCharAt":
                    sb.Sb[Vm.AsInt(args[0])] = (char)Vm.AsInt(args[1]);
                    return null;
                case "substring":
                case "subSequence":
                {
                    int start = Vm.AsInt(args[0]);
                    if (args.Length == 1) return sb.Sb.ToString(start, sb.Sb.Length - start);
                    int end = Vm.AsInt(args[1]);
                    return sb.Sb.ToString(start, end - start);
                }
                case "indexOf":
                {
                    int from = args.Length > 1 ? Vm.AsInt(args[1]) : 0;
                    return sb.Sb.ToString().IndexOf((string)args[0], Math.Max(0, from), StringComparison.Ordinal);
                }
                case "lastIndexOf":
                {
                    string s = sb.Sb.ToString();
                    int from = args.Length > 1 ? Math.Min(Vm.AsInt(args[1]), s.Length - 1) : s.Length - 1;
                    return from < 0 ? -1 : s.LastIndexOf((string)args[0], from, StringComparison.Ordinal);
                }
                case "getChars":
                    sb.Sb.CopyTo(Vm.AsInt(args[0]), (char[])args[2], Vm.AsInt(args[3]), Vm.AsInt(args[1]) - Vm.AsInt(args[0]));
                    return null;
            }
            throw new MissingMethodException("StringBuilder." + name + desc);
        }

        private static void AppendTo(JStringBuilder sb, string desc, object[] args)
        {
            // StringBuffer overrides append() with a covariant return type, so javac emits
            // (...)Ljava/lang/StringBuffer; while StringBuilder uses ...StringBuilder;.
            desc = desc.Replace("Ljava/lang/StringBuffer;", "Ljava/lang/StringBuilder;");
            object v = args[0];
            switch (desc)
            {
                case "(Ljava/lang/String;)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((string)v ?? "null"); return;
                case "(Ljava/lang/CharSequence;)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(v == null ? "null" : Libraries.Str(v)); return;
                case "(Ljava/lang/CharSequence;II)Ljava/lang/StringBuilder;":
                {
                    string cs = v == null ? "null" : Libraries.Str(v);
                    int s = Vm.AsInt(args[1]), e = Vm.AsInt(args[2]);
                    sb.Sb.Append(cs, s, e - s); return;
                }
                case "(I)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Vm.AsInt(v)); return;
                case "(J)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Vm.AsLong(v)); return;
                case "(C)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((char)Vm.AsInt(v)); return;
                case "(Z)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Vm.AsInt(v) != 0 ? "true" : "false"); return;
                case "(Ljava/lang/Object;)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(Libraries.Str(v)); return;
                case "(D)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(JavaFormat.Double(Vm.AsDouble(v))); return;
                case "(F)Ljava/lang/StringBuilder;":
                    sb.Sb.Append(JavaFormat.Float(Vm.AsFloat(v))); return;
                case "([C)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((char[])v); return;
                case "([CII)Ljava/lang/StringBuilder;":
                    sb.Sb.Append((char[])v, Vm.AsInt(args[1]), Vm.AsInt(args[2])); return;
            }
            throw new MissingMethodException("StringBuilder.append" + desc);
        }

        private static void InsertTo(JStringBuilder sb, string desc, object[] args)
        {
            int off = Vm.AsInt(args[0]);
            object v = args[1];
            desc = desc.Replace("Ljava/lang/StringBuffer;", "Ljava/lang/StringBuilder;");
            switch (desc)
            {
                case "(ILjava/lang/String;)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, (string)v ?? "null"); return;
                case "(ILjava/lang/CharSequence;)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, v == null ? "null" : Libraries.Str(v)); return;
                case "(ILjava/lang/Object;)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, Libraries.Str(v)); return;
                case "(I[C)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, (char[])v); return;
                case "(I[CII)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, new string((char[])v, Vm.AsInt(args[2]), Vm.AsInt(args[3]))); return;
                case "(IZ)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, Vm.AsInt(v) != 0 ? "true" : "false"); return;
                case "(IC)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, (char)Vm.AsInt(v)); return;
                case "(II)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, Vm.AsInt(v)); return;
                case "(IJ)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, Vm.AsLong(v)); return;
                case "(IF)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, JavaFormat.Float(Vm.AsFloat(v))); return;
                case "(ID)Ljava/lang/StringBuilder;":
                    sb.Sb.Insert(off, JavaFormat.Double(Vm.AsDouble(v))); return;
            }
            throw new MissingMethodException("StringBuilder.insert" + desc);
        }

        public static bool IsHostInstance(object o, string cn)
        {
            if (o is string) return cn == "java/lang/String" || cn == "java/lang/CharSequence" || cn == "java/lang/Comparable";
            if (o is JStringBuilder) return cn == "java/lang/StringBuilder" || cn == "java/lang/CharSequence" || cn == "java/lang/StringBuffer";
            if (o is JRuntime) return cn == "java/lang/Runtime" || cn == "java/lang/Object";
            if (o is JPrintStream) return cn == "java/io/PrintStream" || cn == "java/io/OutputStream" || cn == "java/lang/Object";
            if (o is JM3GObject) return cn == "java/lang/Object" || M3g.IsInstance((JM3GObject)o, cn);
            var jt = o as JThrowable;
            if (jt != null) return LibraryIsA(jt.ClassName, cn);
            if (o is JDisplay) return cn == "javax/microedition/lcdui/Display";
            if (o is JGraphics) return cn == "javax/microedition/lcdui/Graphics";
            if (o is JDirectGraphics) return cn == "com/nokia/mid/ui/DirectGraphics";
            if (o is MicroEmu.Lcdui.Image) return cn == "javax/microedition/lcdui/Image";
            if (o is MicroEmu.Lcdui.Font) return cn == "javax/microedition/lcdui/Font";
            if (o is MicroEmu.Lcdui.Ticker) return cn == "javax/microedition/lcdui/Ticker";
            if (o is Command) return cn == "javax/microedition/lcdui/Command";
            if (o is AlertType) return cn == "javax/microedition/lcdui/AlertType";
            if (o is ChoiceGroup) return cn == "javax/microedition/lcdui/ChoiceGroup" || cn == "javax/microedition/lcdui/Choice" || cn == "javax/microedition/lcdui/Item";
            if (o is Gauge) return cn == "javax/microedition/lcdui/Gauge" || cn == "javax/microedition/lcdui/Item";
            if (o is DateField) return cn == "javax/microedition/lcdui/DateField" || cn == "javax/microedition/lcdui/Item";
            if (o is ImageItem) return cn == "javax/microedition/lcdui/ImageItem" || cn == "javax/microedition/lcdui/Item";
            if (o is TextField) return cn == "javax/microedition/lcdui/TextField" || cn == "javax/microedition/lcdui/Item";
            if (o is Spacer) return cn == "javax/microedition/lcdui/Spacer" || cn == "javax/microedition/lcdui/Item";
            if (o is StringItem) return cn == "javax/microedition/lcdui/StringItem" || cn == "javax/microedition/lcdui/Item";
            if (o is Item) return cn == "javax/microedition/lcdui/Item";
            if (o is Form) return cn == "javax/microedition/lcdui/Form" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is MicroEmu.Lcdui.List) return cn == "javax/microedition/lcdui/List" || cn == "javax/microedition/lcdui/Choice" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is TextBox) return cn == "javax/microedition/lcdui/TextBox" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is Alert) return cn == "javax/microedition/lcdui/Alert" || cn == "javax/microedition/lcdui/Screen" || cn == "javax/microedition/lcdui/Displayable";
            if (o is Displayable) return cn == "javax/microedition/lcdui/Displayable";
            if (o is JRecordStore) return cn == "javax/microedition/rms/RecordStore";
            if (o is JRecordEnumeration) return cn == "javax/microedition/rms/RecordEnumeration";
            if (o is MicroEmu.Media.Player) return cn == "javax/microedition/media/Player" || cn == "javax/microedition/media/Controllable";
            if (o is MicroEmu.Media.IVolumeControl)
                return cn == "javax/microedition/media/control/VolumeControl" || cn == "javax/microedition/media/Control";
            if (o is MicroEmu.Media.MicRecordControl)
                return cn == "javax/microedition/media/control/RecordControl" || cn == "javax/microedition/media/Control";
            if (o is MicroEmu.Media.CameraVideoControl)
                return cn == "javax/microedition/media/control/VideoControl" || cn == "javax/microedition/media/Control";
            if (o is MicroEmu.Media.IToneControl)
                return cn == "javax/microedition/media/control/ToneControl" || cn == "javax/microedition/media/Control";
            if (o is MicroEmu.Media.IControl)
                return cn == "javax/microedition/media/Control";
            if (o is MicroEmu.Media.NokiaSound)
                return cn == "com/nokia/mid/sound/Sound";
            if (o is MicroEmu.Io.IConnection)
                return cn == "javax/microedition/io/Connection"
                    || (o is MicroEmu.Io.JFileConnection && cn == "javax/microedition/io/file/FileConnection")
                    || (o is MicroEmu.Io.IInputConnection && (cn == "javax/microedition/io/InputConnection" || cn == "javax/microedition/io/StreamConnection" || cn == "javax/microedition/io/ContentConnection" || cn == "javax/microedition/io/HttpConnection" || cn == "javax/microedition/io/HttpsConnection"))
                    || (o is MicroEmu.Io.IOutputConnection && cn == "javax/microedition/io/OutputConnection");
            if (o is System.IO.Stream) return cn == "java/io/InputStream" || cn == "java/io/OutputStream";
            if (o is JEnumeration) return cn == "java/util/Enumeration";
            if (o is JVector) return cn == "java/util/Vector" || cn == "java/util/List" || cn == "java/util/Collection";
            if (o is JRandom) return cn == "java/util/Random";
            if (o is JHashtable) return cn == "java/util/Hashtable" || cn == "java/util/Map";
            if (o is JDate) return cn == "java/util/Date";
            if (o is JCalendar) return cn == "java/util/Calendar" || cn == "java/util/GregorianCalendar";
            if (o is JTimeZone) return cn == "java/util/TimeZone";
            if (o is JStringTokenizer) return cn == "java/util/StringTokenizer" || cn == "java/util/Enumeration";
            if (o is JProperties) return cn == "java/util/Properties" || cn == "java/util/Hashtable" || cn == "java/util/Dictionary" || cn == "java/util/Map";
            if (o is JThread) return cn == "java/lang/Thread" || cn == "java/lang/Runnable";
            if (o is JInteger) return cn == "java/lang/Integer" || cn == "java/lang/Number";
            if (o is JBoxed) return cn == ((JBoxed)o).ClassName || cn == "java/lang/Number";
            if (o is int) return cn == "java/lang/Integer" || cn == "java/lang/Number";
            if (o is long) return cn == "java/lang/Long" || cn == "java/lang/Number";
            if (o is double) return cn == "java/lang/Double" || cn == "java/lang/Number";
            if (o is float) return cn == "java/lang/Float" || cn == "java/lang/Number";
            if (o is byte[]) return cn == "[B" || cn == "[Z" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is char[]) return cn == "[C" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is short[]) return cn == "[S" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is int[]) return cn == "[I" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is long[]) return cn == "[J" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is float[]) return cn == "[F" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is double[]) return cn == "[D" || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is object[]) return cn.StartsWith("[", StringComparison.Ordinal) || cn == "java/lang/Cloneable" || cn == "java/io/Serializable";
            if (o is JLambda) return cn == ((JLambda)o).InterfaceName;
            if (o is JClassObj) return cn == "java/lang/Class" || cn == "java/io/Serializable";
            return false;
        }
    }
}
