import {
  FaBreadSlice,
  FaCoffee,
  FaConciergeBell,
  FaDumbbell,
  FaGlassMartiniAlt,
  FaInfinity,
  FaParking,
  FaPaw,
  FaShuttleVan,
  FaSnowflake,
  FaSpa,
  FaSwimmingPool,
  FaUtensils,
  FaWifi,
} from "react-icons/fa";

// Keys are the names of HotelService on the backend; the order is the order of the filter.
export const HOTEL_SERVICES = {
  FreeWifi: { label: "Free Wi-Fi", icon: FaWifi },
  AirConditioning: { label: "Air conditioning", icon: FaSnowflake },
  Pool: { label: "Swimming pool", icon: FaSwimmingPool },
  Parking: { label: "Parking", icon: FaParking },
  Breakfast: { label: "Breakfast", icon: FaCoffee },
  HalfBoard: { label: "Half board", icon: FaBreadSlice },
  AllInclusive: { label: "All inclusive", icon: FaInfinity },
  Minibar: { label: "Minibar", icon: FaGlassMartiniAlt },
  PetsAllowed: { label: "Pets allowed", icon: FaPaw },
  AirportShuttle: { label: "Airport shuttle", icon: FaShuttleVan },
  Spa: { label: "Spa", icon: FaSpa },
  FitnessCenter: { label: "Fitness center", icon: FaDumbbell },
  Restaurant: { label: "Restaurant", icon: FaUtensils },
  RoomService: { label: "Room service", icon: FaConciergeBell },
};

export const HOTEL_SERVICE_TYPES = Object.keys(HOTEL_SERVICES);

// An unknown type (a newer backend) is still shown, just without a nice label.
export const serviceInfo = (type) => HOTEL_SERVICES[type] ?? { label: type, icon: FaConciergeBell };

// Must match Service.PriceForStay on the backend: a paid facility is charged per night, the airport shuttle once per stay.
export const chargedOncePerStay = (type) => type === "AirportShuttle";

export const servicePriceForStay = (type, price, nights) => Number(price) * (chargedOncePerStay(type) ? 1 : nights);

export const priceUnit = (type) => (chargedOncePerStay(type) ? "stay" : "night");

export const formatServicePrice = (price, type) =>
  Number(price) > 0 ? `+$${Number(price)} / ${priceUnit(type)}` : "Included";
