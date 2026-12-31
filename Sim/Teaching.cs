namespace WenXian.Sim;

public sealed partial class World {
    string ApprenticeshipBlock(Actor master,Actor pupil){
        if(master==pupil)return "不能拜自己为师";
        if(master.Child||pupil.Child)return "双方成年后方可拜师";
        if(master.Family?.Mate==pupil.Id||pupil.Family?.Mate==master.Id)return "道侣不可结为师徒";
        if(pupil.Teacher!=0)return "已有师承，请先解除旧师承";
        if(master.Pupils.Count>=PupilLimit)return "师门名额已满";
        if(WouldCycle(master,pupil))return "此举会令师承循环";
        return "";
    }
    void BindApprentice(Actor master,Actor pupil){
        master.Pupils.Add(pupil.Id);pupil.Teacher=master.Id;pupil.TeacherSince=Tick;
        CancelDate(master,pupil.Id);
        ForgetInterest(master,pupil.Id);ForgetInterest(pupil,master.Id);
    }
    public string TeachingStatus(Actor p){
        if(Get(p.Id)!=p||p.End<=Tick)return "已不在世";
        if(p.Child)return "尚未成年";
        if(p.Encounter!=null)return "正在交手";
        if(p.Moving)return "正在途中";
        if(p.Devil)return "尚未清醒";
        if(p.Plan!=null||p.Mind.Interrupted)return "已有约在身";
        if(!Free(p))return p.Action()+"中";
        return "";
    }
    // -1 means establish the relationship only. Check the selected art BEFORE making
    // either biography, trade or kinship changes, even for a previously eligible pair.
    public string LessonBlock(Actor teacher,Actor pupil,int law){
        string why=TeachingStatus(teacher);
        if(why!="")return "师父"+why;
        if(teacher==pupil)return "不能拜自己为师";
        if(teacher.Site!=pupil.Site)return "尚未同地";
        why=TeachingStatus(pupil);
        if(why!="")return why;
        if(pupil.Teacher==0){
            if(ApprenticeshipBlock(teacher,pupil) is {Length:>0} reason)return reason;
        }else if(pupil.Teacher!=teacher.Id)return "已有师父";
        if(!InConversation(teacher,pupil))return "须当面交谈";
        if(law>=0&&(OnPassage(teacher)||OnPassage(pupil)))return "请离开通道再授业";
        if(law==-1)return pupil.Teacher==0?"":"已是弟子";
        if((uint)law>=(uint)Laws.Count||!teacher.Arts.Contains(law))return "师父未学此法";
        var f=Laws[law];
        if(pupil.Arts.Contains(law))return "已经掌握";
        if(pupil.Studying(law) is {NeedsTeacher:false})return "已在自行研习";
        if(pupil.Rank<f.Need)return "须达"+Lore.Ranks[f.Need];
        if(!CanStudy(pupil,f))return f.Basic?"限法修、灵修":"限"+PathName(f.School);
        return "";
    }
    public bool GuideLesson(Actor teacher,Actor pupil,int law){
        if(LessonBlock(teacher,pupil,law)!="")return false;
        if(pupil.Teacher==0&&!Apprentice(teacher,pupil,true,true))return false;
        return law==-1||BeginLesson(teacher,pupil,law);
    }
}
