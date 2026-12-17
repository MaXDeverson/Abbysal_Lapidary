using Zenject;

namespace Game.Orientation
{
    /// <summary>
    /// Binds <see cref="IOrientationService"/>. Belongs in the project context: <c>OrientationInstaller.Install(Container);</c>
    /// </summary>
    public sealed class OrientationInstaller : Installer<OrientationInstaller>
    {
        public override void InstallBindings()
        {
            Container.BindInterfacesTo<OrientationService>().FromMethod(_ => new OrientationService()).AsSingle();
        }
    }
}
