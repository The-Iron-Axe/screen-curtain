using System.Threading.Tasks;

namespace ScreenCurtain
{
    internal sealed partial class MainWindow
    {
        private Task RunTestsAsync()
        {
            string report = Program.Arguments[1];
            return Program.Arguments[0] switch
            {
                "--self-test-resources" => ResourceTests.RunAsync(this, report),
                "--self-test-numbering" => SelfTest.RunNumberingAsync(this, report),
                _ => SelfTest.RunAsync(this, report)
            };
        }
    }
}
