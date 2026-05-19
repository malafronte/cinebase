// DateRail - Reusable horizontal date rail component
// Uses LOCAL dates throughout (not UTC) to avoid timezone shift bugs.
// Usage:
//   const rail = DateRail.create('rail-container', { days: 14, onDateSelected: (date) => { ... } });

const DateRail = {
  create(containerId, options = {}) {
    const days = options.days || 14;
    const onDateSelected = options.onDateSelected || function() {};

    const container = document.getElementById(containerId);
    if (!container) return null;

    let selectedDate = null;
    const dates = [];
    const today = new Date();
    today.setHours(0, 0, 0, 0);

    for (let i = 0; i < days; i++) {
      const d = new Date(today);
      d.setDate(today.getDate() + i);
      dates.push(d);
    }

    function localDateKey(date) {
      const y = date.getFullYear();
      const m = String(date.getMonth() + 1).padStart(2, '0');
      const d = String(date.getDate()).padStart(2, '0');
      return `${y}-${m}-${d}`;
    }

    function createIcon(className) {
      const icon = document.createElement('i');
      icon.className = className;
      return icon;
    }

    function createArrowButton(direction, ariaLabel, iconClass) {
      const button = document.createElement('button');
      button.className = `date-rail-arrow date-rail-arrow-${direction}`;
      button.type = 'button';
      button.setAttribute('aria-label', ariaLabel);
      button.appendChild(createIcon(iconClass));
      return button;
    }

    function createDateButton(date, index, dayNames, monthNames) {
      const dateKey = localDateKey(date);
      const isSelected = selectedDate && localDateKey(selectedDate) === dateKey;
      const isToday = index === 0;

      const button = document.createElement('button');
      button.className = `date-rail-btn${isSelected ? ' date-rail-btn-active' : ''}`;
      button.dataset.date = dateKey;
      button.type = 'button';

      const dayName = document.createElement('span');
      dayName.className = 'date-rail-day-name';
      dayName.textContent = isToday ? 'Oggi' : dayNames[date.getDay()];

      const dayNum = document.createElement('span');
      dayNum.className = 'date-rail-day-num';
      dayNum.textContent = String(date.getDate());

      const monthName = document.createElement('span');
      monthName.className = 'date-rail-month';
      monthName.textContent = monthNames[date.getMonth()];

      button.append(dayName, dayNum, monthName);
      button.addEventListener('click', () => {
        const parts = dateKey.split('-');
        selectedDate = new Date(parseInt(parts[0], 10), parseInt(parts[1], 10) - 1, parseInt(parts[2], 10));
        selectedDate.setHours(0, 0, 0, 0);
        render();
        if (onDateSelected) onDateSelected(selectedDate);
      });

      return button;
    }

    function render() {
      const dayNames = ['Dom', 'Lun', 'Mar', 'Mer', 'Gio', 'Ven', 'Sab'];
      const monthNames = ['Gen', 'Feb', 'Mar', 'Apr', 'Mag', 'Giu', 'Lug', 'Ago', 'Set', 'Ott', 'Nov', 'Dic'];

      const wrapper = document.createElement('div');
      wrapper.className = 'relative';

      const prevBtn = createArrowButton('left', 'Date precedenti', 'fa-solid fa-chevron-left');
      const nextBtn = createArrowButton('right', 'Date successive', 'fa-solid fa-chevron-right');
      const scrollEl = document.createElement('div');
      scrollEl.className = 'date-rail-scroll';

      dates.forEach((date, index) => {
        scrollEl.appendChild(createDateButton(date, index, dayNames, monthNames));
      });

      prevBtn.addEventListener('click', () => {
        scrollEl.scrollBy({ left: -200, behavior: 'smooth' });
      });

      nextBtn.addEventListener('click', () => {
        scrollEl.scrollBy({ left: 200, behavior: 'smooth' });
      });

      wrapper.append(prevBtn, scrollEl, nextBtn);
      container.replaceChildren(wrapper);
    }

    function setSelectedDate(date) {
      selectedDate = date;
      render();
    }

    function getSelectedDate() {
      return selectedDate;
    }

    function getDateKey(date) {
      return localDateKey(date);
    }

    selectedDate = dates[0];
    render();

    return {
      setSelectedDate,
      getSelectedDate,
      getDateKey,
      render
    };
  }
};
