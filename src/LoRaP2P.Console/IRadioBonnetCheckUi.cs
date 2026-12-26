namespace LoRaP2P.Console;

internal interface IRadioBonnetCheckUi
{
    void ShowRadioStatus(bool detected);

    RadioBonnetButtons ReadButtons();

    void ShowButtons(RadioBonnetButtons buttons);
}