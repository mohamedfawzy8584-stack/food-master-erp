using FoodMasterERP.Core;

namespace FoodMasterERP.App;

public sealed class AppServices
{
    public Db Db { get; }
    public MasterData Md { get; }
    public Inventory Inv { get; }
    public Documents Docs { get; }
    public Treasury Treasury { get; }
    public Reports Reports { get; }
    public Dashboard Dashboard { get; }
    public BackupService Backup { get; }
    public CompanySettings Settings { get; private set; }

    public AppServices(Db db)
    {
        Db = db;
        Md = new MasterData(db);
        Inv = new Inventory(db);
        Docs = new Documents(db, Md, Inv);
        Treasury = new Treasury(db, Md);
        Reports = new Reports(db, Inv, Treasury, Md);
        Dashboard = new Dashboard(db, Inv, Md);
        Backup = new BackupService(db, Md);
        Settings = Md.Settings();
    }

    public void ReloadSettings() => Settings = Md.Settings();
}
