using Panda.Core.Localization;

namespace Panda.Core.Updates;

public sealed class UpdateCorruptedException() : Exception(Strings.Update_Corrupted);
