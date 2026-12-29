namespace Panda.Core.Configuration;

public sealed record InstanceLockResult(InstanceLock? Lock, bool ExistingWasShown);
