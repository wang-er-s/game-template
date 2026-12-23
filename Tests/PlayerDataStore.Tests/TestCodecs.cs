using ET;

namespace PlayerDataStore.Tests
{
    internal static class TestCodecs
    {
        public const int SchemaVersion = 1;

        public static readonly IPlayerDocumentCodec<PlayerModuleData> Player = new PlayerModuleDocumentCodec();

        public static readonly IPlayerDocumentCodec<BackpackModuleData> Backpack = new BackpackModuleDocumentCodec();

        public static readonly IPlayerDocumentCodec<AchievementModuleData> Achievement = new AchievementModuleDocumentCodec();

        public static readonly IPlayerDocumentCodec<TaskModuleData> Task = new TaskModuleDocumentCodec();

        public static readonly IPlayerDocumentCodec<RankModuleData> Rank = new RankModuleDocumentCodec();

        public static readonly IPlayerDocumentCodec<SignInModuleData> SignIn = new SignInModuleDocumentCodec();

        public static T RoundTrip<T>(IPlayerDocumentCodec<T> codec, T data)
        {
            byte[] payload = codec.Encode(data);
            return codec.Decode(payload);
        }
    }
}
