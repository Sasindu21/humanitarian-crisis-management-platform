import { t } from './i18n.js'

const districtContacts = 'https://www.drrweb.dmc.gov.lk/index.php?Itemid=271&id=94&lang=en&option=com_content&view=article'

const support = {
  shelters: {
    title: 'Find local shelter guidance',
    description: 'Ask the Disaster Management Centre or your district coordinating unit about current shelter locations, capacity and accessibility.',
    availability: 'Shelter capacity, occupancy and placements are unavailable in this workspace.',
    links: [
      { title: 'District disaster management contacts', publisher: 'Disaster Management Centre', url: districtContacts },
      { title: 'Disaster Management Centre call centre', publisher: 'Call 117 from Sri Lanka', url: 'tel:117' },
    ],
  },
  volunteers: {
    title: 'Volunteer with Sri Lanka Red Cross',
    description: 'Find out how to apply and contact the nearest branch for volunteering opportunities.',
    availability: 'Volunteer profiles, availability and task assignments are unavailable in this workspace.',
    links: [
      { title: 'Volunteering opportunities and application', publisher: 'Sri Lanka Red Cross Society', url: 'https://www.redcross.lk/volunteers/' },
      { title: 'Contact a district branch', publisher: 'Sri Lanka Red Cross Society', url: 'https://www.redcross.lk/contact-us/' },
    ],
  },
  organizations: {
    title: 'Contact relief organizations or donate',
    description: 'Use published contact and donation channels for the organizations below.',
    availability: 'Organization registration, aid pledges and donation records are unavailable in this workspace.',
    links: [
      { title: 'Contact a district coordinating unit', publisher: 'Disaster Management Centre', url: districtContacts },
      { title: 'Official donation information', publisher: 'Sri Lanka Red Cross Society', url: 'https://www.redcross.lk/get-involved/help-now/' },
    ],
  },
}

export default function SupportPage({ page, showAvailability = false }) {
  const { title, description, availability, links } = support[page]

  return (
    <section className="panel" aria-labelledby="support-heading">
      <div className="panel-header">
        <div>
          <h2 id="support-heading">{t(title)}</h2>
          <p>{t(description)}</p>
        </div>
      </div>
      <ul className="support-links">
        {links.map(({ title: label, publisher, url }) => (
          <li key={url}>
            <a href={url}>
              <strong>{t(label)}</strong>
              <span>{t(publisher)}</span>
            </a>
          </li>
        ))}
      </ul>
      {showAvailability && <p className="module-status">{t(availability)}</p>}
    </section>
  )
}
