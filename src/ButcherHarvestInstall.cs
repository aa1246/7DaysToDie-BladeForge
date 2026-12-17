using System;

namespace BladeForgeButcherResearch
{
    internal static class ButcherHarvestInstall
    {
        internal static bool TryRoute(Func<bool> install, Action rollback)
        {
            try
            {
                if (install()) return true;
            }
            catch (Exception) { }
            // Each route owns a different Harmony ID. Roll back only that route.
            rollback();
            return false;
        }

        internal static bool InstallOptionalReceipt(bool entityReady,Func<bool> install,Action undo)
            =>entityReady&&install!=null&&TryRoute(install,undo);

        internal static (bool entity, bool block) Install(Func<bool> common, Action undoCommon,
            Func<bool> entity, Action undoEntity, Func<bool> block, Action undoBlock)
        {
            if (!TryRoute(common, undoCommon)) return default;
            bool e = entity != null && TryRoute(entity, undoEntity);
            bool b = block != null && TryRoute(block, undoBlock);
            if (!e && !b) undoCommon();
            return (e, b);
        }
    }
}
