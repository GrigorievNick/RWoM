using System;
using System.Reflection;
using Verse;

namespace TorannMagic
{
    // Reflection bridge to the optional core mod (huginn.rwom.core). The main
    // assembly has no compile-time core reference; every core API call goes
    // through this bridge and degrades to a no-op when the core is absent.
    public static class CoreBridge
    {
        private delegate bool TryResolveDelegate(string spellId, out Def def);

        private const string CoreTypeName = "TorannMagic.Core.AbilityCore";
        private const string ExtensionTypeName = "TorannMagic.Core.SpellIdentityExtension";
        private static bool _scanned;
        private static Action<string, Def> _register;
        private static TryResolveDelegate _tryResolve;
        private static Func<Pawn, bool> _externalCasting;
        private static Action<Pawn, Def, LocalTargetInfo, string, float> _raiseSpellCast;
        private static Action<Pawn, string, int, int, int> _raiseClassChanged;
        private static Action<string, int, int, int> _raiseAtlasNodeChanged;
        private static readonly FieldInfo _pawnAbilityVerbField =
            typeof(AbilityUser.PawnAbility).GetField("verb", BindingFlags.Instance | BindingFlags.NonPublic);

        public static LocalTargetInfo ResolveAbilityTarget(AbilityUser.PawnAbility ability, Pawn caster)
        {
            if (ability != null && _pawnAbilityVerbField?.GetValue(ability) is Verb existingVerb)
                return existingVerb.CurrentTarget;
            return caster?.CurJob?.targetA ?? LocalTargetInfo.Invalid;
        }

        public static void NotifySpellCast(Pawn caster, Def abilityDef, LocalTargetInfo target, string resourceId, float resourceCost)
        {
            Scan();
            _raiseSpellCast?.Invoke(caster, abilityDef, target, resourceId, resourceCost);
        }

        public static void NotifyClassChanged(Pawn pawn, string classId, int kind, int oldStage, int newStage)
        {
            Scan();
            _raiseClassChanged?.Invoke(pawn, classId, kind, oldStage, newStage);
        }

        public static void NotifyAtlasNodeChanged(string nodeId, int oldLevel, int newLevel, int essenceSpent)
        {
            Scan();
            _raiseAtlasNodeChanged?.Invoke(nodeId, oldLevel, newLevel, essenceSpent);
        }

        public static bool IsExternallyCasting(Pawn pawn)
        {
            Scan();
            return pawn != null && _externalCasting?.Invoke(pawn) == true;
        }

        public static bool Available
        {
            get { Scan(); return _register != null; }
        }

        private static void Scan()
        {
            if (_scanned) return;
            _scanned = true;
            _externalCasting = null;
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                // ReflectionTypeLoadException-safe: GetType(false) never throws for
                // plain type lookups, and the core is a plain net10 library.
                Type core = assembly.GetType(CoreTypeName, false);
                if (core == null) continue;
                CoreKnowledgeProvider.Bind(assembly);
                var ownership = assembly.GetType("TorannMagic.Core.CastOwnership", false)?.GetMethod("IsCasting", new[] { typeof(Pawn) });
                if (ownership != null) _externalCasting = (Func<Pawn, bool>)Delegate.CreateDelegate(typeof(Func<Pawn, bool>), ownership);
                var registerMethod = core.GetMethod("Register", new[] { typeof(string), typeof(Def) });
                if (registerMethod != null) _register = (Action<string, Def>)Delegate.CreateDelegate(typeof(Action<string, Def>), registerMethod);
                var tryResolveMethod = core.GetMethod("TryResolve", new[] { typeof(string), typeof(Def).MakeByRefType() });
                if (tryResolveMethod != null) _tryResolve = (TryResolveDelegate)Delegate.CreateDelegate(typeof(TryResolveDelegate), tryResolveMethod);

                var eventsType = assembly.GetType("TorannMagic.Core.RWoMEvents", false);
                if (eventsType != null)
                {
                    var mCast = eventsType.GetMethod("RaiseSpellCast", new[] { typeof(Pawn), typeof(Def), typeof(LocalTargetInfo), typeof(string), typeof(float) });
                    if (mCast != null) _raiseSpellCast = (Action<Pawn, Def, LocalTargetInfo, string, float>)Delegate.CreateDelegate(typeof(Action<Pawn, Def, LocalTargetInfo, string, float>), mCast);
                    var mClass = eventsType.GetMethod("RaiseClassChanged", new[] { typeof(Pawn), typeof(string), typeof(int), typeof(int), typeof(int) });
                    if (mClass != null) _raiseClassChanged = (Action<Pawn, string, int, int, int>)Delegate.CreateDelegate(typeof(Action<Pawn, string, int, int, int>), mClass);
                    var mAtlas = eventsType.GetMethod("RaiseAtlasNodeChanged", new[] { typeof(string), typeof(int), typeof(int), typeof(int) });
                    if (mAtlas != null) _raiseAtlasNodeChanged = (Action<string, int, int, int>)Delegate.CreateDelegate(typeof(Action<string, int, int, int>), mAtlas);
                }
                return;
            }
        }

        // Registers a def under its convention spellId plus any declared
        // extension spellId. No-op when the core mod is not loaded.
        public static void RegisterSpell(Def def)
        {
            Scan();
            if (_register == null || def == null || def.defName == null) return;
            _register(SpellIds.Convention(def), def);
            string id = DeclaredId(def);
            if (id != null) _register(id, def);
        }

        // Stable spellId → Def. False means "sleeping knowledge" (no def, never
        // an exception). Always false when the core mod is absent.
        public static bool TryResolve(string spellId, out Def def)
        {
            Scan();
            def = null;
            if (_tryResolve == null || spellId == null) return false;
            return _tryResolve(spellId, out def);
        }

        internal static string DeclaredId(Def def)
        {
            object extension = FindExtension(def);
            string id = extension?.GetType().GetField("spellId")?.GetValue(extension) as string;
            return string.IsNullOrEmpty(id) ? null : id;
        }

        private static object FindExtension(Def def)
        {
            var extensions = def.modExtensions;
            if (extensions == null) return null;
            foreach (DefModExtension extension in extensions)
                if (extension != null && extension.GetType().FullName == ExtensionTypeName)
                    return extension;
            return null;
        }
    }
}
