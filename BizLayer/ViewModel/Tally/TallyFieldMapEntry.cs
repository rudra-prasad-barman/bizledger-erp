namespace BizLayer.ViewModel.Tally;

public sealed record TallyFieldMapEntry(
    string TallyLabel,
    string Section,
    int Order,
    string InputType,
    bool Mandatory,
    string DataSource,
    string Note);
