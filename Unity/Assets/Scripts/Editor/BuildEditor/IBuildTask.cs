
namespace ET
{
    public interface IBuildTask
    {
        IAsyncResult<string> Run(BuildContext context);

        void AfterTask(BuildContext context);
    }

    public interface IFrameworkPrepareBuild
    {
        void PrepareBuild(BuildContext context);
    }

    public interface IFrameworkPostBuild
    {
        void PostBuild(BuildContext context);
    }
}