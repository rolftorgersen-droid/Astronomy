// WPF-projekt tar bort System.IO och System.Net.Http från de automatiska using-satserna
// (för att undvika krock med System.Windows.Shapes.Path). Vi lägger tillbaka dem här.
global using System.IO;
global using System.Net.Http;
