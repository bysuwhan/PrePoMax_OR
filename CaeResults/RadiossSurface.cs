using System.Drawing;
using vtkControl;

namespace CaeResults
{
    public static class RadiossSurface
    {
        public static void ConfigureSpectrum(vtkMaxColorSpectrum spectrum)
        {
            spectrum.Type = vtkColorSpectrumType.RadiossPlastic;
            spectrum.Mode = vtkColorSpectrumMode.Smooth;
            spectrum.ColorBrightness = 0;
            if (spectrum.MinMaxType == vtkColorSpectrumMinMaxType.Automatic)
            {
                spectrum.MinMaxType = vtkColorSpectrumMinMaxType.Manual;
                spectrum.MinUserValue = 0;
                spectrum.MaxUserValue = 0.5;
            }
            spectrum.MinColor = Color.FromArgb(5, 97, 255);
            spectrum.MaxColor = Color.FromArgb(174, 13, 106);
        }
    }
}